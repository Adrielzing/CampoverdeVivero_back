using Campoverde.Application.Common.Models;
using Campoverde.Domain.Common;
using Campoverde.Domain.Enums;
using FluentValidation;

namespace Campoverde.Application.Features.Products;

public sealed record ProductListItemDto(
    Guid Id, string Name, string Slug, string CategoryName, bool IsActive, int TotalStock, decimal? MinPrice, string? ImageUrl);

public sealed record VariantDto(Guid Id, string Label, int? PotDiameterCm, decimal Price, int Stock, bool IsActive);

public sealed record ImageDto(Guid Id, string Url, string Alt, int SortOrder);

public sealed record ProductDetailDto(
    Guid Id, string Name, string Slug, string Description, Guid CategoryId, LightLevel Light, WateringLevel Watering,
    bool IsActive, IReadOnlyList<VariantDto> Variants, IReadOnlyList<ImageDto> Images);

public sealed record SaveProductRequest(string Name, string? Description, Guid CategoryId, LightLevel Light, WateringLevel Watering);

public sealed record SetActiveRequest(bool IsActive);

public sealed record SaveVariantRequest(string Label, int? PotDiameterCm, decimal Price, bool IsActive = true);

public sealed record ProductQuery(string? Search, Guid? CategoryId, int Page = 1, int PageSize = 20);

public interface IProductService
{
    Task<PagedResult<ProductListItemDto>> ListAsync(ProductQuery query, CancellationToken cancellationToken);

    Task<Result<ProductDetailDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<ProductDetailDto>> CreateAsync(SaveProductRequest request, CancellationToken cancellationToken);

    Task<Result<ProductDetailDto>> UpdateAsync(Guid id, SaveProductRequest request, CancellationToken cancellationToken);

    Task<Result<ProductDetailDto>> SetActiveAsync(Guid id, bool isActive, CancellationToken cancellationToken);

    Task<Result<VariantDto>> AddVariantAsync(Guid productId, SaveVariantRequest request, CancellationToken cancellationToken);

    Task<Result<VariantDto>> UpdateVariantAsync(Guid variantId, SaveVariantRequest request, CancellationToken cancellationToken);
}

public sealed class SaveProductRequestValidator : AbstractValidator<SaveProductRequest>
{
    public SaveProductRequestValidator()
    {
        RuleFor(r => r.Name).NotEmpty().Length(2, 120).Must(n => n is not null && n.Any(char.IsLetterOrDigit))
            .WithMessage("Escribe un nombre de 2 a 120 caracteres.");
        RuleFor(r => r.Description).MaximumLength(2000).WithMessage("La descripción admite hasta 2000 caracteres.");
        RuleFor(r => r.CategoryId).NotEmpty().WithMessage("Elige una categoría.");
        RuleFor(r => r.Light).IsInEnum().WithMessage("Nivel de luz no válido.");
        RuleFor(r => r.Watering).IsInEnum().WithMessage("Nivel de riego no válido.");
    }
}

public sealed class SaveVariantRequestValidator : AbstractValidator<SaveVariantRequest>
{
    public SaveVariantRequestValidator()
    {
        RuleFor(r => r.Label).NotEmpty().MaximumLength(60).WithMessage("Escribe el tamaño (hasta 60 caracteres).");
        RuleFor(r => r.PotDiameterCm).InclusiveBetween(1, 300).WithMessage("El diámetro de maceta no es válido.");
        RuleFor(r => r.Price).InclusiveBetween(0.01m, 100_000m).PrecisionScale(10, 2, true)
            .WithMessage("El precio debe ser mayor que cero y tener hasta dos decimales.");
    }
}
