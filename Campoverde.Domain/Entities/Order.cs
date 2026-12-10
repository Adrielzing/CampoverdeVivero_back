using Campoverde.Domain.Common;
using Campoverde.Domain.Enums;

namespace Campoverde.Domain.Entities;

public class Order : BaseAuditableEntity
{
    /// <summary>Correlativo de la base; el código visible es CV-número.</summary>
    public long Number { get; set; }
    public OrderSource Source { get; set; }
    public OrderStatus Status { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public DeliveryMethod Delivery { get; set; }
    public string? Sector { get; set; }
    /// <summary>Punto de entrega que marcó el cliente en el mapa; es opcional.</summary>
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public decimal Subtotal { get; set; }
    public decimal? ShippingCost { get; set; }
    /// <summary>Clave secreta del enlace de seguimiento.</summary>
    public string TrackingKey { get; set; } = string.Empty;
    /// <summary>Cuenta del cliente, si algún día la tiene.</summary>
    public Guid? CustomerUserId { get; set; }
    public ICollection<OrderItem> Items { get; set; } = [];
    public ICollection<OrderStatusChange> History { get; set; } = [];

    public string Code => $"CV-{Number}";
    public decimal Total => Subtotal + (ShippingCost ?? 0);
}

/// <summary>Copia de nombre, tamaño y precio al momento del pedido.</summary>
public class OrderItem
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid OrderId { get; set; }
    public Guid VariantId { get; set; }
    public ProductVariant Variant { get; set; } = null!;
    public string ProductName { get; set; } = string.Empty;
    public string VariantLabel { get; set; } = string.Empty;
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
}

public class OrderStatusChange
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid OrderId { get; set; }
    public OrderStatus Status { get; set; }
    /// <summary>Vacío cuando lo hizo el cliente al enviar el pedido.</summary>
    public Guid? UserId { get; set; }
    public User? User { get; set; }
    public DateTimeOffset At { get; set; } = DateTimeOffset.UtcNow;
}
