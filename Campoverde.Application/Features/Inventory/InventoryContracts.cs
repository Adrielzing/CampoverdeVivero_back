using Campoverde.Domain.Common;
using Campoverde.Domain.Enums;
using FluentValidation;

namespace Campoverde.Application.Features.Inventory;

public sealed record StockMovementRequest(int Quantity, StockReason Reason, string? Note);

public sealed record StockLevelDto(Guid VariantId, int Stock);

public sealed record StockMovementDto(Guid Id, int Quantity, StockReason Reason, string? Note, string UserName, DateTimeOffset CreatedAt);

public interface IInventoryService
{
    /// <summary>Mueve stock y anota el movimiento en la misma transacción. Devuelve el stock resultante.</summary>
    Task<Result<int>> ApplyAsync(
        Guid variantId, int quantity, StockReason reason, Guid userId, Guid? orderId, string? note, CancellationToken cancellationToken);

    /// <summary>Ingreso o ajuste manual desde el panel.</summary>
    Task<Result<StockLevelDto>> RegisterAsync(Guid variantId, StockMovementRequest request, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<StockMovementDto>>> HistoryAsync(Guid variantId, CancellationToken cancellationToken);
}

public sealed class StockMovementRequestValidator : AbstractValidator<StockMovementRequest>
{
    public StockMovementRequestValidator()
    {
        // Las ventas y devoluciones solo las genera el sistema desde un pedido.
        RuleFor(r => r.Reason).Must(r => r is StockReason.Intake or StockReason.Adjustment)
            .WithMessage("Solo se permiten ingresos y ajustes.");
        RuleFor(r => r.Quantity).NotEqual(0).InclusiveBetween(-100_000, 100_000).WithMessage("La cantidad no es válida.");
        RuleFor(r => r.Quantity).GreaterThan(0).When(r => r.Reason == StockReason.Intake)
            .WithMessage("Un ingreso debe ser mayor que cero.");
        RuleFor(r => r.Note).NotEmpty().When(r => r.Reason == StockReason.Adjustment)
            .WithMessage("Explica el motivo del ajuste.");
        RuleFor(r => r.Note).MaximumLength(200).WithMessage("La nota admite hasta 200 caracteres.");
    }
}
