using Campoverde.Application.Common.Interfaces;
using Campoverde.Application.Features.Products;
using Campoverde.Domain.Common;
using Campoverde.Domain.Entities;
using Campoverde.Domain.Errors;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Campoverde.Infrastructure.Services;

public sealed class ProductImageService(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IFileStorage storage,
    IAuditLog audit,
    ILogger<ProductImageService> logger) : IProductImageService
{
    public const long MaxBytes = 3 * 1024 * 1024;
    public const int MaxPerProduct = 6;

    public async Task<Result<ImageDto>> AddAsync(Guid productId, Stream content, long length, string? alt, CancellationToken cancellationToken)
    {
        if (length > MaxBytes)
        {
            return CatalogErrors.ImageTooLarge;
        }

        // El formato se decide por los primeros bytes, no por el nombre ni el Content-Type del cliente.
        var header = new byte[12];
        var read = await content.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, cancellationToken);
        if (DetectExtension(header.AsSpan(0, read)) is not { } extension)
        {
            return CatalogErrors.ImageInvalidFormat;
        }

        content.Position = 0;
        return await unitOfWork.ExecuteInTransactionAsync<Result<ImageDto>>(async ct =>
        {
            // Bloquea la planta: dos subidas simultáneas no pueden pasar del límite.
            await db.Database.ExecuteSqlAsync($"SELECT 1 FROM products WHERE id = {productId} FOR UPDATE", ct);
            var product = await db.Products.FirstOrDefaultAsync(p => p.Id == productId && !p.IsDeleted, ct);
            if (product is null)
            {
                return CatalogErrors.ProductNotFound;
            }

            var orders = await db.ProductImages.Where(i => i.ProductId == productId && !i.IsDeleted)
                .Select(i => i.SortOrder).ToListAsync(ct);
            if (orders.Count >= MaxPerProduct)
            {
                return CatalogErrors.ImageLimit;
            }

            var path = await storage.SaveAsync(content, extension, ct);
            unitOfWork.OnRollback(() => storage.DeleteAsync(path, CancellationToken.None));

            var text = string.IsNullOrWhiteSpace(alt) ? product.Name : alt.Trim();
            var image = new ProductImage
            {
                ProductId = productId,
                Path = path,
                Alt = text.Length > 160 ? text[..160] : text,
                SortOrder = orders.Count == 0 ? 0 : orders.Max() + 1,
            };
            db.ProductImages.Add(image);
            await db.SaveChangesAsync(ct);
            logger.LogInformation("Image added {ImageId} product={ProductId}", image.Id, productId);
            audit.Add("create", "image", image.Id, null, new { productId, image.Path });
            return new ImageDto(image.Id, ProductService.FilesPrefix + image.Path, image.Alt, image.SortOrder);
        }, cancellationToken);
    }

    public async Task<Result> RemoveAsync(Guid productId, Guid imageId, CancellationToken cancellationToken)
    {
        var image = await db.ProductImages.FirstOrDefaultAsync(
            i => i.Id == imageId && i.ProductId == productId && !i.IsDeleted, cancellationToken);
        if (image is null)
        {
            return Result.Failure(CatalogErrors.ImageNotFound);
        }

        image.IsDeleted = true;
        image.DeletedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Image removed {ImageId} product={ProductId}", imageId, productId);
        audit.Add("delete", "image", imageId, new { productId, image.Path }, null);
        return Result.Success();
    }

    public async Task<Result> ReorderAsync(Guid productId, ImageOrderRequest request, CancellationToken cancellationToken)
    {
        var images = await db.ProductImages.Where(i => i.ProductId == productId && !i.IsDeleted).ToListAsync(cancellationToken);
        var ids = request.ImageIds ?? [];
        if (ids.Length != images.Count || !images.All(i => ids.Contains(i.Id)))
        {
            return Result.Failure(CatalogErrors.ImageNotFound);
        }

        foreach (var image in images)
        {
            image.SortOrder = Array.IndexOf(ids, image.Id);
        }

        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Images reordered product={ProductId}", productId);
        return Result.Success();
    }

    private static string? DetectExtension(ReadOnlySpan<byte> header)
    {
        if (header.StartsWith(new byte[] { 0xFF, 0xD8, 0xFF }))
        {
            return "jpg";
        }

        if (header.StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
        {
            return "png";
        }

        return header.Length >= 12 && header.StartsWith("RIFF"u8) && header[8..12].SequenceEqual("WEBP"u8) ? "webp" : null;
    }
}
