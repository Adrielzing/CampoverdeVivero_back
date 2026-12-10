using Campoverde.Application.Common.Models;
using Campoverde.Domain.Common;
using Campoverde.Domain.Enums;
using FluentValidation;

namespace Campoverde.Application.Features.Orders;

public sealed record OrderLineRequest(Guid VariantId, int Quantity, decimal ExpectedPrice);

public sealed record PlaceOrderRequest(
    OrderLineRequest[] Items, string CustomerName, DeliveryMethod Delivery, string? Sector,
    double? Latitude = null, double? Longitude = null);

public sealed record SaleLineRequest(Guid VariantId, int Quantity);

public sealed record InStoreSaleRequest(SaleLineRequest[] Items, string? CustomerName);

public sealed record UpdateOrderRequest(string? Phone, decimal? ShippingCost);

public sealed record OrderItemDto(string ProductName, string VariantLabel, decimal UnitPrice, int Quantity);

public sealed record PlacedOrderDto(string Code, string TrackingKey, decimal Subtotal, IReadOnlyList<OrderItemDto> Items);

public sealed record TrackingStepDto(OrderStatus Status, DateTimeOffset At);

/// <summary>Lo que ve quien tiene el enlace: sin nombres ni teléfono.</summary>
public sealed record TrackingDto(
    string Code, OrderStatus Status, DateTimeOffset CreatedAt, DeliveryMethod Delivery, decimal Subtotal,
    decimal? ShippingCost, decimal Total, IReadOnlyList<OrderItemDto> Items, IReadOnlyList<TrackingStepDto> History);

public sealed record OrderListItemDto(
    Guid Id, string Code, OrderSource Source, OrderStatus Status, string CustomerName, decimal Total, DateTimeOffset CreatedAt);

public sealed record OrderHistoryDto(OrderStatus Status, DateTimeOffset At, string? UserName);

public sealed record OrderDetailDto(
    Guid Id, string Code, OrderSource Source, OrderStatus Status, string CustomerName, string? Phone, DeliveryMethod Delivery,
    string? Sector, double? Latitude, double? Longitude, decimal Subtotal, decimal? ShippingCost, decimal Total,
    string TrackingKey, DateTimeOffset CreatedAt, IReadOnlyList<OrderItemDto> Items, IReadOnlyList<OrderHistoryDto> History);

public sealed record OrderQuery(OrderStatus? Status, string? Search, int Page = 1, int PageSize = 20);

public enum OrderAction
{
    Confirm,
    Pay,
    Deliver,
    Cancel,
}

public interface IPublicOrderService
{
    Task<Result<PlacedOrderDto>> PlaceAsync(PlaceOrderRequest request, CancellationToken cancellationToken);

    Task<Result<TrackingDto>> TrackAsync(string trackingKey, CancellationToken cancellationToken);
}

public interface IOrderManagementService
{
    Task<PagedResult<OrderListItemDto>> ListAsync(OrderQuery query, CancellationToken cancellationToken);

    Task<Result<OrderDetailDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<OrderDetailDto>> UpdateAsync(Guid id, UpdateOrderRequest request, CancellationToken cancellationToken);

    Task<Result<OrderDetailDto>> ActAsync(Guid id, OrderAction action, CancellationToken cancellationToken);

    Task<Result<OrderDetailDto>> SellInStoreAsync(InStoreSaleRequest request, CancellationToken cancellationToken);
}

public sealed class PlaceOrderRequestValidator : AbstractValidator<PlaceOrderRequest>
{
    public PlaceOrderRequestValidator()
    {
        RuleFor(r => r.Items).NotEmpty().Must(i => i is null || i.Length <= 30).WithMessage("El pedido debe tener entre 1 y 30 líneas.");
        RuleForEach(r => r.Items).Must(i => i is { Quantity: >= 1 and <= 100 }).WithMessage("Cada cantidad debe estar entre 1 y 100.");
        RuleFor(r => r.CustomerName).NotEmpty().Length(2, 80).WithMessage("Escribe tu nombre.");
        RuleFor(r => r.Delivery).IsInEnum().WithMessage("Elige cómo recibirás el pedido.");
        RuleFor(r => r.Sector).NotEmpty().When(r => r.Delivery == DeliveryMethod.Delivery).WithMessage("Escribe tu sector.");
        RuleFor(r => r.Sector).MaximumLength(120).WithMessage("El sector admite hasta 120 caracteres.");
        RuleFor(r => r.Latitude).InclusiveBetween(-90d, 90d).WithMessage("La ubicación no es válida.");
        RuleFor(r => r.Longitude).InclusiveBetween(-180d, 180d).WithMessage("La ubicación no es válida.");
        RuleFor(r => r).Must(r => (r.Latitude is null) == (r.Longitude is null)).WithName("Latitude")
            .WithMessage("La ubicación no es válida.");
    }
}

public sealed class InStoreSaleRequestValidator : AbstractValidator<InStoreSaleRequest>
{
    public InStoreSaleRequestValidator()
    {
        RuleFor(r => r.Items).NotEmpty().Must(i => i is null || i.Length <= 50).WithMessage("Agrega al menos una planta.");
        RuleForEach(r => r.Items).Must(i => i is { Quantity: >= 1 and <= 1000 }).WithMessage("Cantidad no válida.");
        RuleFor(r => r.CustomerName).MaximumLength(80).WithMessage("El nombre admite hasta 80 caracteres.");
    }
}

public sealed class UpdateOrderRequestValidator : AbstractValidator<UpdateOrderRequest>
{
    public UpdateOrderRequestValidator()
    {
        RuleFor(r => r.Phone).Matches("^[0-9+ ()-]{7,20}$").When(r => !string.IsNullOrWhiteSpace(r.Phone))
            .WithMessage("El teléfono no es válido.");
        RuleFor(r => r.ShippingCost).InclusiveBetween(0m, 1000m).PrecisionScale(10, 2, true)
            .When(r => r.ShippingCost is not null).WithMessage("El costo de envío no es válido.");
    }
}
