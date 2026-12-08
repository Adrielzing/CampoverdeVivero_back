using Campoverde.Domain.Common;

namespace Campoverde.Application.Features.Products;

public sealed record ImageOrderRequest(Guid[] ImageIds);

public interface IProductImageService
{
    Task<Result<ImageDto>> AddAsync(Guid productId, Stream content, long length, string? alt, CancellationToken cancellationToken);

    Task<Result> RemoveAsync(Guid productId, Guid imageId, CancellationToken cancellationToken);

    Task<Result> ReorderAsync(Guid productId, ImageOrderRequest request, CancellationToken cancellationToken);
}
