using Campoverde.Application.Common.Extensions;
using Campoverde.Application.Common.Interfaces;
using Campoverde.Application.Features.Inventory;
using Campoverde.Domain.Common;
using Campoverde.Domain.Entities;
using Campoverde.Domain.Enums;
using Campoverde.Domain.Errors;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Campoverde.Infrastructure.Services;

public sealed class InventoryService(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    ICurrentUserService currentUser,
    IValidator<StockMovementRequest> validator,
    IAuditLog audit,
    ILogger<InventoryService> logger) : IInventoryService
{
    public Task<Result<int>> ApplyAsync(
        Guid variantId, int quantity, StockReason reason, Guid userId, Guid? orderId, string? note, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionAsync<Result<int>>(async ct =>
        {
            // La condición va en el mismo UPDATE: dos salidas simultáneas no pueden dejar stock negativo.
            var changed = await db.ProductVariants
                .Where(v => v.Id == variantId && !v.IsDeleted && v.Stock + quantity >= 0)
                .ExecuteUpdateAsync(u => u.SetProperty(v => v.Stock, v => v.Stock + quantity), ct);
            if (changed == 0)
            {
                return await db.ProductVariants.AnyAsync(v => v.Id == variantId && !v.IsDeleted, ct)
                    ? CatalogErrors.InsufficientStock
                    : CatalogErrors.VariantNotFound;
            }

            db.StockMovements.Add(new StockMovement
            {
                VariantId = variantId,
                Quantity = quantity,
                Reason = reason,
                UserId = userId,
                OrderId = orderId,
                Note = note,
            });
            await db.SaveChangesAsync(ct);

            var stock = await db.ProductVariants.Where(v => v.Id == variantId).Select(v => v.Stock).SingleAsync(ct);
            logger.LogInformation("Stock moved {VariantId} {Quantity} {Reason} by {ActorId} -> {Stock}",
                variantId, quantity, reason, userId, stock);
            return stock;
        }, cancellationToken);

    public async Task<Result<StockLevelDto>> RegisterAsync(Guid variantId, StockMovementRequest request, CancellationToken cancellationToken)
    {
        if (await validator.CheckAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var result = await ApplyAsync(
            variantId, request.Quantity, request.Reason, currentUser.UserId!.Value, null, request.Note?.Trim(), cancellationToken);
        if (result.IsFailure)
        {
            return result.Error;
        }

        audit.Add("stock", "variant", variantId,
            new { Stock = result.Value - request.Quantity },
            new { Stock = result.Value, request.Quantity, request.Reason, request.Note });
        return new StockLevelDto(variantId, result.Value);
    }

    public async Task<Result<IReadOnlyList<StockMovementDto>>> HistoryAsync(Guid variantId, CancellationToken cancellationToken)
    {
        if (!await db.ProductVariants.AnyAsync(v => v.Id == variantId, cancellationToken))
        {
            return CatalogErrors.VariantNotFound;
        }

        return await db.StockMovements.AsNoTracking()
            .Where(m => m.VariantId == variantId)
            .OrderByDescending(m => m.CreatedAt)
            .Take(100)
            .Select(m => new StockMovementDto(m.Id, m.Quantity, m.Reason, m.Note, m.User.FullName, m.CreatedAt))
            .ToListAsync(cancellationToken);
    }
}
