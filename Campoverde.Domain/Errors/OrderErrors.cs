using Campoverde.Domain.Common;

namespace Campoverde.Domain.Errors;

public static class OrderErrors
{
    public static readonly Error NotFound = Error.NotFound("Order.NotFound", "No encontramos ese pedido.");

    public static readonly Error InvalidTransition =
        Error.Conflict("Order.InvalidTransition", "El pedido ya no está en un estado que permita esa acción.");

    public static Error Unavailable(IReadOnlyList<string> details) =>
        Error.Conflict("Order.Unavailable", "Alguna planta ya no está disponible.", details);

    public static Error PriceChanged(IReadOnlyList<string> details) =>
        Error.Conflict("Order.PriceChanged", "Cambió el precio de alguna planta. Revisa tu carrito.", details);

    public static Error OutOfStock(IReadOnlyList<string> details) =>
        Error.Conflict("Order.OutOfStock", "No hay unidades suficientes. Revisa tu carrito.", details);
}
