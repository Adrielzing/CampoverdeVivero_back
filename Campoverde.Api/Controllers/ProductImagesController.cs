using Campoverde.Api.Extensions;
using Campoverde.Api.Filters;
using Campoverde.Application.Features.Products;
using Campoverde.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Campoverde.Api.Controllers;

[ApiController]
[Route("api/v1/admin/products/{id:guid}/images")]
[Authorize(Roles = RoleConstants.CatalogManagers)]
[Tags("Products")]
public class ProductImagesController(IProductImageService images) : ControllerBase
{
    [HttpPost]
    [Idempotent]
    [RequestSizeLimit(4 * 1024 * 1024)]
    public async Task<IActionResult> Add(Guid id, IFormFile file, [FromForm] string? alt, CancellationToken cancellationToken)
    {
        await using var content = file.OpenReadStream();
        return (await images.AddAsync(id, content, file.Length, alt, cancellationToken)).ToActionResult(this);
    }

    [HttpDelete("{imageId:guid}")]
    public async Task<IActionResult> Remove(Guid id, Guid imageId, CancellationToken cancellationToken) =>
        (await images.RemoveAsync(id, imageId, cancellationToken)).ToActionResult(this);

    [HttpPut("order")]
    public async Task<IActionResult> Reorder(Guid id, ImageOrderRequest request, CancellationToken cancellationToken) =>
        (await images.ReorderAsync(id, request, cancellationToken)).ToActionResult(this);
}
