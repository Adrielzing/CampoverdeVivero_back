using Campoverde.Application.Common.Interfaces;
using Campoverde.Application.Common.Models;
using Campoverde.Application.Features.Store;
using Campoverde.Domain.Common;
using Campoverde.Domain.Entities;
using Campoverde.Domain.Errors;
using Microsoft.EntityFrameworkCore;

namespace Campoverde.Infrastructure.Services;

public sealed class StoreCatalogService(IApplicationDbContext db) : IStoreCatalogService
{
    private const int LowStockUnits = 3;

    public async Task<IReadOnlyList<StoreCategoryDto>> CategoriesAsync(CancellationToken cancellationToken) =>
        await db.Categories.AsNoTracking()
            .Where(c => c.IsActive && !c.IsDeleted
                && c.Products.Any(p => p.IsActive && !p.IsDeleted && p.Variants.Any(v => v.IsActive && !v.IsDeleted)))
            .OrderBy(c => c.Name)
            .Select(c => new StoreCategoryDto(c.Name, c.Slug))
            .ToListAsync(cancellationToken);

    public async Task<PagedResult<StoreProductListItemDto>> ProductsAsync(StoreQuery query, CancellationToken cancellationToken)
    {
        var paging = new PaginationParams { PageNumber = query.Page, PageSize = query.PageSize };
        var products = Visible();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
            products = products.Where(p => EF.Functions.ILike(p.Name, $"%{term}%", "\\"));
        }

        if (!string.IsNullOrWhiteSpace(query.Category))
        {
            products = products.Where(p => p.Category.Slug == query.Category);
        }

        var total = await products.CountAsync(cancellationToken);
        var items = await products
            .OrderBy(p => p.Name).ThenBy(p => p.Id)
            .Skip((paging.PageNumber - 1) * paging.PageSize)
            .Take(paging.PageSize)
            .Select(p => new StoreProductListItemDto(
                p.Name,
                p.Slug,
                p.Category.Name,
                p.Variants.Where(v => v.IsActive && !v.IsDeleted).Min(v => v.Price),
                p.Variants.Any(v => v.IsActive && !v.IsDeleted && v.Stock > 0),
                p.Variants.Where(v => v.IsActive && !v.IsDeleted).Sum(v => v.Stock) <= LowStockUnits,
                p.Images.Where(i => !i.IsDeleted).OrderBy(i => i.SortOrder)
                    .Select(i => ProductService.FilesPrefix + i.Path).FirstOrDefault()))
            .ToListAsync(cancellationToken);

        return new PagedResult<StoreProductListItemDto>(items, total, paging.PageNumber, paging.PageSize);
    }

    public async Task<Result<StoreProductDto>> ProductAsync(string slug, CancellationToken cancellationToken)
    {
        var product = await Visible().Include(p => p.Category).Include(p => p.Variants).Include(p => p.Images)
            .FirstOrDefaultAsync(p => p.Slug == slug, cancellationToken);
        if (product is null)
        {
            return CatalogErrors.ProductNotFound;
        }

        return new StoreProductDto(
            product.Name, product.Slug, product.Description, product.Category.Name, product.Light, product.Watering,
            product.Variants.Where(v => v.IsActive && !v.IsDeleted).OrderBy(v => v.Price)
                .Select(v => new StoreVariantDto(v.Id, v.Label, v.PotDiameterCm, v.Price, v.Stock)).ToList(),
            product.Images.Where(i => !i.IsDeleted).OrderBy(i => i.SortOrder)
                .Select(i => new StoreImageDto(ProductService.FilesPrefix + i.Path, i.Alt)).ToList());
    }

    /// <summary>Publicada, en una categoría activa y con al menos un tamaño activo.</summary>
    private IQueryable<Product> Visible() => db.Products.AsNoTracking().Where(p =>
        p.IsActive && !p.IsDeleted && p.Category.IsActive && !p.Category.IsDeleted
        && p.Variants.Any(v => v.IsActive && !v.IsDeleted));
}
