using Campoverde.Domain.Common;

namespace Campoverde.Domain.Entities;

/// <summary>Un tamaño de una planta: el precio y el stock viven aquí.</summary>
public class ProductVariant : BaseAuditableEntity
{
    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public string Label { get; set; } = string.Empty;
    public int? PotDiameterCm { get; set; }
    public decimal Price { get; set; }
    public int Stock { get; set; }
    public bool IsActive { get; set; } = true;
}
