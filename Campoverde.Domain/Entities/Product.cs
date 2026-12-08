using Campoverde.Domain.Common;
using Campoverde.Domain.Enums;

namespace Campoverde.Domain.Entities;

public class Product : BaseAuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public Guid CategoryId { get; set; }
    public Category Category { get; set; } = null!;
    public LightLevel Light { get; set; } = LightLevel.Medium;
    public WateringLevel Watering { get; set; } = WateringLevel.Medium;
    public bool IsActive { get; set; }

    public ICollection<ProductVariant> Variants { get; set; } = new List<ProductVariant>();
    public ICollection<ProductImage> Images { get; set; } = new List<ProductImage>();
}
