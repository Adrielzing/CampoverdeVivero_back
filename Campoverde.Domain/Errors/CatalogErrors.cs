using Campoverde.Domain.Common;

namespace Campoverde.Domain.Errors;

public static class CatalogErrors
{
    public static readonly Error CategoryNotFound = Error.NotFound("Category.NotFound", "No encontramos esa categoría.");
    public static readonly Error CategoryNameTaken = Error.Conflict("Category.NameTaken", "Ya existe una categoría con ese nombre.");
    public static readonly Error ProductNotFound = Error.NotFound("Product.NotFound", "No encontramos esa planta.");
    public static readonly Error NoActiveVariant = Error.Conflict("Product.NoActiveVariant", "Agrega un tamaño activo antes de publicar la planta.");
    public static readonly Error VariantNotFound = Error.NotFound("Variant.NotFound", "No encontramos ese tamaño.");
    public static readonly Error VariantLabelTaken = Error.Conflict("Variant.LabelTaken", "La planta ya tiene ese tamaño.");
    public static readonly Error InsufficientStock = Error.Conflict("Stock.Insufficient", "No hay stock suficiente.");
}
