using System.Security.Cryptography;
using Campoverde.Application.Common.Extensions;
using Campoverde.Application.Common.Interfaces;
using Campoverde.Application.Common.Models;
using Campoverde.Application.Features.Inventory;
using Campoverde.Application.Features.Orders;
using Campoverde.Domain.Common;
using Campoverde.Domain.Entities;
using Campoverde.Domain.Enums;
using Campoverde.Domain.Errors;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Campoverde.Infrastructure.Services;

public sealed class OrderManagementService(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IInventoryService inventory,
    ICurrentUserService currentUser,
    IValidator<InStoreSaleRequest> saleValidator,
    IValidator<UpdateOrderRequest> updateValidator,
    IAuditLog audit,
    ILogger<OrderManagementService> logger) : IOrderManagementService
{
    public async Task<PagedResult<OrderListItemDto>> ListAsync(OrderQuery query, CancellationToken cancellationToken)
    {
        var paging = new PaginationParams { PageNumber = query.Page, PageSize = query.PageSize };
        var orders = db.Orders.AsNoTracking().Where(o => !o.IsDeleted);
        if (query.Status is { } status)
        {
            orders = orders.Where(o => o.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            // «CV-1001» o «1001» buscan por código; lo demás, por nombre.
            if (long.TryParse(term.StartsWith("CV-", StringComparison.OrdinalIgnoreCase) ? term[3..] : term, out var number))
            {
                orders = orders.Where(o => o.Number == number);
            }
            else
            {
                var escaped = term.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
                orders = orders.Where(o => EF.Functions.ILike(o.CustomerName, $"%{escaped}%", "\\"));
            }
        }

        var total = await orders.CountAsync(cancellationToken);
        var page = await orders.OrderByDescending(o => o.Number)
            .Skip((paging.PageNumber - 1) * paging.PageSize)
            .Take(paging.PageSize)
            .ToListAsync(cancellationToken);
        var items = page.Select(o => new OrderListItemDto(o.Id, o.Code, o.Source, o.Status, o.CustomerName, o.Total, o.CreatedAt)).ToList();
        return new PagedResult<OrderListItemDto>(items, total, paging.PageNumber, paging.PageSize);
    }

    public async Task<Result<OrderDetailDto>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var order = await db.Orders.AsNoTracking()
            .Include(o => o.Items).Include(o => o.History).ThenInclude(h => h.User)
            .FirstOrDefaultAsync(o => o.Id == id && !o.IsDeleted, cancellationToken);
        return order is null ? OrderErrors.NotFound : ToDto(order);
    }

    public async Task<Result<OrderDetailDto>> UpdateAsync(Guid id, UpdateOrderRequest request, CancellationToken cancellationToken)
    {
        if (await updateValidator.CheckAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var order = await db.Orders.FirstOrDefaultAsync(o => o.Id == id && !o.IsDeleted, cancellationToken);
        if (order is null)
        {
            return OrderErrors.NotFound;
        }

        // Entregado o cancelado: el importe ya no se toca.
        if (order.Status is OrderStatus.Delivered or OrderStatus.Cancelled)
        {
            return OrderErrors.InvalidTransition;
        }

        var before = new { order.ShippingCost };
        order.Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();
        order.ShippingCost = request.ShippingCost;
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Order {OrderCode} updated shipping={ShippingCost}", order.Code, order.ShippingCost);
        audit.Add("update", "order", id, before, new { order.ShippingCost });
        return await GetAsync(id, cancellationToken);
    }

    public Task<Result<OrderDetailDto>> ActAsync(Guid id, OrderAction action, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionAsync<Result<OrderDetailDto>>(async ct =>
        {
            // El cambio solo ocurre si el pedido sigue en el estado de partida: aunque lleguen dos
            // peticiones con claves distintas, una sola lo aplica.
            OrderStatus to;
            var stockSign = 0;
            switch (action)
            {
                case OrderAction.Confirm:
                    to = OrderStatus.Confirmed;
                    if (!await MoveAsync(id, to, [OrderStatus.New], ct))
                    {
                        return await RefusedAsync(id, ct);
                    }

                    stockSign = -1;
                    break;
                case OrderAction.Pay:
                    to = OrderStatus.Paid;
                    if (!await MoveAsync(id, to, [OrderStatus.Confirmed], ct))
                    {
                        return await RefusedAsync(id, ct);
                    }

                    break;
                case OrderAction.Deliver:
                    to = OrderStatus.Delivered;
                    if (!await MoveAsync(id, to, [OrderStatus.Paid], ct))
                    {
                        return await RefusedAsync(id, ct);
                    }

                    break;
                default:
                    to = OrderStatus.Cancelled;
                    // Solo vuelve el stock de un pedido que ya lo había descontado.
                    if (await MoveAsync(id, to, [OrderStatus.Confirmed, OrderStatus.Paid], ct))
                    {
                        stockSign = 1;
                    }
                    else if (!await MoveAsync(id, to, [OrderStatus.New], ct))
                    {
                        return await RefusedAsync(id, ct);
                    }

                    break;
            }

            if (stockSign != 0 && await ApplyStockAsync(id, stockSign, ct) is { } failure)
            {
                return failure;
            }

            db.OrderStatusChanges.Add(new OrderStatusChange { OrderId = id, Status = to, UserId = currentUser.UserId });
            await db.SaveChangesAsync(ct);
            logger.LogInformation("Order {OrderId} -> {Status} by {ActorId}", id, to, currentUser.UserId);
            audit.Add("status", "order", id, null, new { Status = to });
            return await GetAsync(id, ct);
        }, cancellationToken);

    public async Task<Result<OrderDetailDto>> SellInStoreAsync(InStoreSaleRequest request, CancellationToken cancellationToken)
    {
        if (await saleValidator.CheckAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var lines = request.Items.GroupBy(i => i.VariantId).Select(g => (VariantId: g.Key, Quantity: g.Sum(i => i.Quantity))).ToList();
        var ids = lines.Select(l => l.VariantId).ToList();

        return await unitOfWork.ExecuteInTransactionAsync<Result<OrderDetailDto>>(async ct =>
        {
            var variants = await db.ProductVariants.Include(v => v.Product)
                .Where(v => ids.Contains(v.Id) && !v.IsDeleted)
                .ToDictionaryAsync(v => v.Id, ct);
            if (variants.Count != ids.Count)
            {
                return CatalogErrors.VariantNotFound;
            }

            var userId = currentUser.UserId!.Value;
            // Venta de mostrador: se paga y se entrega en el momento.
            var order = new Order
            {
                Source = OrderSource.InStore,
                Status = OrderStatus.Delivered,
                CustomerName = string.IsNullOrWhiteSpace(request.CustomerName) ? "Venta en el local" : request.CustomerName.Trim(),
                Delivery = DeliveryMethod.Pickup,
                TrackingKey = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)),
                Items = lines.Select(l => OrderFactory.Item(variants[l.VariantId], l.Quantity)).ToList(),
                History = [new OrderStatusChange { Status = OrderStatus.Delivered, UserId = userId }],
            };
            order.Subtotal = order.Items.Sum(i => i.UnitPrice * i.Quantity);
            db.Orders.Add(order);
            await db.SaveChangesAsync(ct);

            if (await ApplyStockAsync(order.Id, -1, ct) is { } failure)
            {
                return failure;
            }

            logger.LogInformation("In-store sale {OrderCode} subtotal={Subtotal} by {ActorId}", order.Code, order.Subtotal, userId);
            audit.Add("create", "order", order.Id, null, new { order.Code, order.Subtotal, order.Source });
            return await GetAsync(order.Id, ct);
        }, cancellationToken);
    }

    private async Task<bool> MoveAsync(Guid id, OrderStatus to, OrderStatus[] from, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        var now = DateTimeOffset.UtcNow;
        return await db.Orders.Where(o => o.Id == id && !o.IsDeleted && from.Contains(o.Status))
            .ExecuteUpdateAsync(u => u
                .SetProperty(o => o.Status, to)
                .SetProperty(o => o.UpdatedAt, now)
                .SetProperty(o => o.UpdatedBy, userId), cancellationToken) == 1;
    }

    private async Task<Error> RefusedAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Orders.AnyAsync(o => o.Id == id && !o.IsDeleted, cancellationToken)
            ? OrderErrors.InvalidTransition
            : OrderErrors.NotFound;

    /// <summary>Si una línea falla, se devuelve el error y la transacción deshace todo.</summary>
    private async Task<Error?> ApplyStockAsync(Guid orderId, int sign, CancellationToken cancellationToken)
    {
        // Siempre en el mismo orden, para que dos pedidos no se bloqueen entre sí.
        var items = await db.Orders.Where(o => o.Id == orderId).SelectMany(o => o.Items)
            .OrderBy(i => i.VariantId).Select(i => new { i.VariantId, i.Quantity })
            .ToListAsync(cancellationToken);
        var reason = sign < 0 ? StockReason.Sale : StockReason.Return;
        foreach (var item in items)
        {
            var result = await inventory.ApplyAsync(
                item.VariantId, sign * item.Quantity, reason, currentUser.UserId!.Value, orderId, null, cancellationToken);
            if (result.IsFailure)
            {
                return result.Error;
            }
        }

        return null;
    }

    private static OrderDetailDto ToDto(Order o) => new(
        o.Id, o.Code, o.Source, o.Status, o.CustomerName, o.Phone, o.Delivery, o.Sector, o.Latitude, o.Longitude, o.Subtotal, o.ShippingCost, o.Total,
        o.TrackingKey, o.CreatedAt,
        o.Items.OrderBy(i => i.ProductName).Select(OrderFactory.ToDto).ToList(),
        o.History.OrderBy(h => h.At).Select(h => new OrderHistoryDto(h.Status, h.At, h.User?.FullName)).ToList());
}
