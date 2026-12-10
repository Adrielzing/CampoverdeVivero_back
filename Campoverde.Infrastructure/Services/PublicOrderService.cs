using System.Globalization;
using System.Security.Cryptography;
using Campoverde.Application.Common.Extensions;
using Campoverde.Application.Common.Interfaces;
using Campoverde.Application.Features.Orders;
using Campoverde.Domain.Common;
using Campoverde.Domain.Entities;
using Campoverde.Domain.Enums;
using Campoverde.Domain.Errors;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Campoverde.Infrastructure.Services;

public sealed class PublicOrderService(
    IApplicationDbContext db,
    IValidator<PlaceOrderRequest> validator,
    IAuditLog audit,
    ILogger<PublicOrderService> logger) : IPublicOrderService
{
    public async Task<Result<PlacedOrderDto>> PlaceAsync(PlaceOrderRequest request, CancellationToken cancellationToken)
    {
        if (await validator.CheckAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        // El mismo tamaño en dos líneas se suma antes de mirar el stock.
        var lines = request.Items.GroupBy(i => i.VariantId)
            .Select(g => (VariantId: g.Key, Quantity: g.Sum(i => i.Quantity), g.First().ExpectedPrice))
            .ToList();
        var ids = lines.Select(l => l.VariantId).ToList();
        var variants = await db.ProductVariants.AsNoTracking().Include(v => v.Product).ThenInclude(p => p.Category)
            .Where(v => ids.Contains(v.Id))
            .ToDictionaryAsync(v => v.Id, cancellationToken);

        // Precios y existencias salen siempre de la base.
        var unavailable = lines.Where(l => !variants.TryGetValue(l.VariantId, out var v) || !IsOnSale(v))
            .Select(l => variants.TryGetValue(l.VariantId, out var v) ? Name(v) : "Una planta de tu carrito")
            .ToList();
        if (unavailable.Count > 0)
        {
            return OrderErrors.Unavailable(unavailable);
        }

        var repriced = lines.Where(l => variants[l.VariantId].Price != l.ExpectedPrice)
            .Select(l => $"{Name(variants[l.VariantId])}: ahora cuesta ${variants[l.VariantId].Price.ToString("0.00", CultureInfo.InvariantCulture)}")
            .ToList();
        if (repriced.Count > 0)
        {
            return OrderErrors.PriceChanged(repriced);
        }

        var missing = lines.Where(l => variants[l.VariantId].Stock < l.Quantity)
            .Select(l => $"{Name(variants[l.VariantId])}: quedan {variants[l.VariantId].Stock}")
            .ToList();
        if (missing.Count > 0)
        {
            return OrderErrors.OutOfStock(missing);
        }

        var order = new Order
        {
            Source = OrderSource.Web,
            Status = OrderStatus.New,
            CustomerName = request.CustomerName.Trim(),
            Delivery = request.Delivery,
            Sector = request.Delivery == DeliveryMethod.Delivery ? request.Sector!.Trim() : null,
            Latitude = request.Delivery == DeliveryMethod.Delivery ? request.Latitude : null,
            Longitude = request.Delivery == DeliveryMethod.Delivery ? request.Longitude : null,
            TrackingKey = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)),
            Items = lines.Select(l => OrderFactory.Item(variants[l.VariantId], l.Quantity)).ToList(),
            History = [new OrderStatusChange { Status = OrderStatus.New }],
        };
        order.Subtotal = order.Items.Sum(i => i.UnitPrice * i.Quantity);
        db.Orders.Add(order);
        await db.SaveChangesAsync(cancellationToken);

        // Sin datos del cliente en logs ni bitácora.
        logger.LogInformation("Order created {OrderCode} lines={Lines} subtotal={Subtotal}", order.Code, order.Items.Count, order.Subtotal);
        audit.Add("create", "order", order.Id, null, new { order.Code, order.Subtotal, order.Source });
        return new PlacedOrderDto(order.Code, order.TrackingKey, order.Subtotal, order.Items.Select(OrderFactory.ToDto).ToList());
    }

    public async Task<Result<TrackingDto>> TrackAsync(string trackingKey, CancellationToken cancellationToken)
    {
        var order = await db.Orders.AsNoTracking().Include(o => o.Items).Include(o => o.History)
            .FirstOrDefaultAsync(o => o.TrackingKey == trackingKey && !o.IsDeleted, cancellationToken);
        if (order is null)
        {
            return OrderErrors.NotFound;
        }

        return new TrackingDto(
            order.Code, order.Status, order.CreatedAt, order.Delivery, order.Subtotal, order.ShippingCost, order.Total,
            order.Items.OrderBy(i => i.ProductName).Select(OrderFactory.ToDto).ToList(),
            order.History.OrderBy(h => h.At).Select(h => new TrackingStepDto(h.Status, h.At)).ToList());
    }

    private static bool IsOnSale(ProductVariant v) =>
        v.IsActive && !v.IsDeleted && v.Product.IsActive && !v.Product.IsDeleted
        && v.Product.Category.IsActive && !v.Product.Category.IsDeleted;

    private static string Name(ProductVariant v) => $"{v.Product.Name} ({v.Label})";
}

internal static class OrderFactory
{
    public static OrderItem Item(ProductVariant variant, int quantity) => new()
    {
        VariantId = variant.Id,
        ProductName = variant.Product.Name,
        VariantLabel = variant.Label,
        UnitPrice = variant.Price,
        Quantity = quantity,
    };

    public static OrderItemDto ToDto(OrderItem i) => new(i.ProductName, i.VariantLabel, i.UnitPrice, i.Quantity);
}
