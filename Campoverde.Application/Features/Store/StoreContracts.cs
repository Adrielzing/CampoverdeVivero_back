using Campoverde.Application.Common.Models;
using Campoverde.Domain.Common;
using Campoverde.Domain.Enums;

namespace Campoverde.Application.Features.Store;

// Solo lo que un visitante puede ver.
public sealed record StoreCategoryDto(string Name, string Slug);

public sealed record StoreProductListItemDto(
    string Name, string Slug, string CategoryName, decimal MinPrice, bool InStock, bool LowStock, string? ImageUrl);

public sealed record StoreVariantDto(Guid Id, string Label, int? PotDiameterCm, decimal Price, int Stock);

public sealed record StoreImageDto(string Url, string Alt);

public sealed record StoreProductDto(
    string Name, string Slug, string Description, string CategoryName, LightLevel Light, WateringLevel Watering,
    IReadOnlyList<StoreVariantDto> Variants, IReadOnlyList<StoreImageDto> Images);

public sealed record StoreQuery(string? Search, string? Category, int Page = 1, int PageSize = 24);

public interface IStoreCatalogService
{
    Task<IReadOnlyList<StoreCategoryDto>> CategoriesAsync(CancellationToken cancellationToken);

    Task<PagedResult<StoreProductListItemDto>> ProductsAsync(StoreQuery query, CancellationToken cancellationToken);

    Task<Result<StoreProductDto>> ProductAsync(string slug, CancellationToken cancellationToken);
}
