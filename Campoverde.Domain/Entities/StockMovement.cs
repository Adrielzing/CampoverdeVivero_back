using Campoverde.Domain.Enums;

namespace Campoverde.Domain.Entities;

/// <summary>Libro de movimientos: solo se agregan filas.</summary>
public class StockMovement
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid VariantId { get; set; }
    public ProductVariant Variant { get; set; } = null!;
    public int Quantity { get; set; }
    public StockReason Reason { get; set; }
    public string? Note { get; set; }
    public Guid? OrderId { get; set; }
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
