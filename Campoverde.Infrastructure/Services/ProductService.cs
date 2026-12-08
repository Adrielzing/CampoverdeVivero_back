using Campoverde.Application.Common.Extensions;
using Campoverde.Application.Common.Interfaces;
using Campoverde.Application.Common.Models;
using Campoverde.Application.Features.Products;
using Campoverde.Domain.Common;
using Campoverde.Domain.Entities;
using Campoverde.Domain.Errors;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Campoverde.Infrastructure.Services;

public sealed class ProductService(
    IApplicationDbContext db,
    IValidator<SaveProductRequest> productValidator,
    IValidator<SaveVariantRequest> variantValidator,
    IAuditLog audit,
    ILogger<ProductService> logger) : IProductService
{
    public const string FilesPrefix = "/files/";

    public async Task<PagedResult<ProductListItemDto>> ListAsync(ProductQuery query, CancellationToken cancellationToken)
    {
        var paging = new PaginationParams { PageNumber = query.Page, PageSize = query.PageSize };
        var products = db.Products.AsNoTracking().Where(p => !p.IsDeleted);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = $"%{Escape(query.Search.Trim())}%";
            products = products.Where(p => EF.Functions.ILike(p.Name, pattern, "\\"));
        }

        if (query.CategoryId is { } categoryId)
        {
            products = products.Where(p => p.CategoryId == categoryId);
        }

        var total = await products.CountAsync(cancellationToken);
        var items = await products
            .OrderBy(p => p.Name).ThenBy(p => p.Id)
            .Skip((paging.PageNumber - 1) * paging.PageSize)
            .Take(paging.PageSize)
            .Select(p => new ProductListItemDto(
                p.Id, p.Name, p.Slug, p.Category.Name, p.IsActive,
                p.Variants.Where(v => !v.IsDeleted && v.IsActive).Sum(v => v.Stock),
                p.Variants.Where(v => !v.IsDeleted && v.IsActive).Min(v => (decimal?)v.Price),
                p.Images.Where(i => !i.IsDeleted).OrderBy(i => i.SortOrder).Select(i => FilesPrefix + i.Path).FirstOrDefault()))
            .ToListAsync(cancellationToken);

        return new PagedResult<ProductListItemDto>(items, total, paging.PageNumber, paging.PageSize);
    }

    public async Task<Result<ProductDetailDto>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var product = await Detail().AsNoTracking().FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted, cancellationToken);
        return product is null ? CatalogErrors.ProductNotFound : ToDto(product);
    }

    public async Task<Result<ProductDetailDto>> CreateAsync(SaveProductRequest request, CancellationToken cancellationToken)
    {
        if (await CheckAsync(request, cancellationToken) is { } error)
        {
            return error;
        }

        var product = new Product();
        Apply(product, request);

        // El slug no cambia al renombrar: así no se rompen los enlaces compartidos.
        var baseSlug = product.Name.ToSlug();
        var taken = await db.Products.Where(p => p.Slug == baseSlug || p.Slug.StartsWith(baseSlug + "-"))
            .Select(p => p.Slug).ToListAsync(cancellationToken);
        product.Slug = baseSlug;
        for (var n = 2; taken.Contains(product.Slug); n++)
        {
            product.Slug = $"{baseSlug}-{n}";
        }

        db.Products.Add(product);
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Product created {ProductId} {Slug}", product.Id, product.Slug);
        audit.Add("create", "product", product.Id, null, Snapshot(product));
        return ToDto(product);
    }

    public async Task<Result<ProductDetailDto>> UpdateAsync(Guid id, SaveProductRequest request, CancellationToken cancellationToken)
    {
        if (await CheckAsync(request, cancellationToken) is { } error)
        {
            return error;
        }

        var product = await Detail().FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted, cancellationToken);
        if (product is null)
        {
            return CatalogErrors.ProductNotFound;
        }

        var before = Snapshot(product);
        Apply(product, request);
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Product updated {ProductId}", product.Id);
        audit.Add("update", "product", product.Id, before, Snapshot(product));
        return ToDto(product);
    }

    public async Task<Result<ProductDetailDto>> SetActiveAsync(Guid id, bool isActive, CancellationToken cancellationToken)
    {
        var product = await Detail().FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted, cancellationToken);
        if (product is null)
        {
            return CatalogErrors.ProductNotFound;
        }

        if (isActive && !product.Variants.Any(v => v.IsActive && !v.IsDeleted))
        {
            return CatalogErrors.NoActiveVariant;
        }

        var before = Snapshot(product);
        product.IsActive = isActive;
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Product {ProductId} active={IsActive}", product.Id, isActive);
        audit.Add("update", "product", product.Id, before, Snapshot(product));
        return ToDto(product);
    }

    public async Task<Result<VariantDto>> AddVariantAsync(Guid productId, SaveVariantRequest request, CancellationToken cancellationToken)
    {
        if (await variantValidator.CheckAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        if (!await db.Products.AnyAsync(p => p.Id == productId && !p.IsDeleted, cancellationToken))
        {
            return CatalogErrors.ProductNotFound;
        }

        var label = request.Label.Trim();
        if (await LabelTakenAsync(productId, label, null, cancellationToken))
        {
            return CatalogErrors.VariantLabelTaken;
        }

        var variant = new ProductVariant { ProductId = productId };
        Apply(variant, request);
        db.ProductVariants.Add(variant);
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Variant created {VariantId} product={ProductId} price={Price}", variant.Id, productId, variant.Price);
        audit.Add("create", "variant", variant.Id, null, ToDto(variant));
        return ToDto(variant);
    }

    public async Task<Result<VariantDto>> UpdateVariantAsync(Guid variantId, SaveVariantRequest request, CancellationToken cancellationToken)
    {
        if (await variantValidator.CheckAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var variant = await db.ProductVariants.Include(v => v.Product).ThenInclude(p => p.Variants)
            .FirstOrDefaultAsync(v => v.Id == variantId && !v.IsDeleted, cancellationToken);
        if (variant is null)
        {
            return CatalogErrors.VariantNotFound;
        }

        if (await LabelTakenAsync(variant.ProductId, request.Label.Trim(), variantId, cancellationToken))
        {
            return CatalogErrors.VariantLabelTaken;
        }

        var before = ToDto(variant);
        Apply(variant, request);
        // Sin ningún tamaño activo la planta deja de publicarse.
        if (variant.Product.IsActive && !variant.Product.Variants.Any(v => v.IsActive && !v.IsDeleted))
        {
            variant.Product.IsActive = false;
            logger.LogInformation("Product {ProductId} unpublished: no active variants", variant.ProductId);
        }

        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Variant updated {VariantId} price {OldPrice} -> {Price}", variant.Id, before.Price, variant.Price);
        audit.Add("update", "variant", variant.Id, before, ToDto(variant));
        return ToDto(variant);
    }

    private async Task<Error?> CheckAsync(SaveProductRequest request, CancellationToken cancellationToken)
    {
        if (await productValidator.CheckAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        return await db.Categories.AnyAsync(c => c.Id == request.CategoryId && !c.IsDeleted, cancellationToken)
            ? null
            : CatalogErrors.CategoryNotFound;
    }

    private Task<bool> LabelTakenAsync(Guid productId, string label, Guid? except, CancellationToken cancellationToken)
    {
        var pattern = Escape(label);
        return db.ProductVariants.AnyAsync(
            v => v.ProductId == productId && v.Id != except && EF.Functions.ILike(v.Label, pattern, "\\"), cancellationToken);
    }

    private static string Escape(string text) => text.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    private IQueryable<Product> Detail() => db.Products.Include(p => p.Variants).Include(p => p.Images);

    private static void Apply(Product product, SaveProductRequest request)
    {
        product.Name = request.Name.Trim();
        product.Description = request.Description?.Trim() ?? string.Empty;
        product.CategoryId = request.CategoryId;
        product.Light = request.Light;
        product.Watering = request.Watering;
    }

    private static void Apply(ProductVariant variant, SaveVariantRequest request)
    {
        variant.Label = request.Label.Trim();
        variant.PotDiameterCm = request.PotDiameterCm;
        variant.Price = request.Price;
        variant.IsActive = request.IsActive;
    }

    private static object Snapshot(Product p) => new { p.Name, p.Description, p.CategoryId, p.Light, p.Watering, p.IsActive };

    private static VariantDto ToDto(ProductVariant v) => new(v.Id, v.Label, v.PotDiameterCm, v.Price, v.Stock, v.IsActive);

    private static ProductDetailDto ToDto(Product p) => new(
        p.Id, p.Name, p.Slug, p.Description, p.CategoryId, p.Light, p.Watering, p.IsActive,
        p.Variants.Where(v => !v.IsDeleted).OrderBy(v => v.Price).Select(ToDto).ToList(),
        p.Images.Where(i => !i.IsDeleted).OrderBy(i => i.SortOrder)
            .Select(i => new ImageDto(i.Id, FilesPrefix + i.Path, i.Alt, i.SortOrder)).ToList());
}
