using Campoverde.Api.Extensions;
using Campoverde.Api.Filters;
using Campoverde.Application.Common.Models;
using Campoverde.Application.Features.Products;
using Campoverde.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Campoverde.Api.Controllers;

[ApiController]
[Route("api/v1/admin")]
[Authorize(Roles = RoleConstants.CatalogManagers)]
[Tags("Products")]
public class ProductsController(IProductService products) : ControllerBase
{
    [HttpGet("products")]
    public async Task<IActionResult> List([FromQuery] ProductQuery query, CancellationToken cancellationToken) =>
        Ok(ApiResponse<PagedResult<ProductListItemDto>>.SuccessResponse(await products.ListAsync(query, cancellationToken)));

    [HttpGet("products/{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        (await products.GetAsync(id, cancellationToken)).ToActionResult(this);

    [HttpPost("products")]
    [Idempotent]
    public async Task<IActionResult> Create(SaveProductRequest request, CancellationToken cancellationToken) =>
        (await products.CreateAsync(request, cancellationToken)).ToActionResult(this);

    [HttpPut("products/{id:guid}")]
    public async Task<IActionResult> Update(Guid id, SaveProductRequest request, CancellationToken cancellationToken) =>
        (await products.UpdateAsync(id, request, cancellationToken)).ToActionResult(this);

    [HttpPut("products/{id:guid}/active")]
    public async Task<IActionResult> SetActive(Guid id, SetActiveRequest request, CancellationToken cancellationToken) =>
        (await products.SetActiveAsync(id, request.IsActive, cancellationToken)).ToActionResult(this);

    [HttpPost("products/{id:guid}/variants")]
    [Idempotent]
    public async Task<IActionResult> AddVariant(Guid id, SaveVariantRequest request, CancellationToken cancellationToken) =>
        (await products.AddVariantAsync(id, request, cancellationToken)).ToActionResult(this);

    [HttpPut("variants/{id:guid}")]
    public async Task<IActionResult> UpdateVariant(Guid id, SaveVariantRequest request, CancellationToken cancellationToken) =>
        (await products.UpdateVariantAsync(id, request, cancellationToken)).ToActionResult(this);
}
