using Campoverde.Api.Extensions;
using Campoverde.Api.Filters;
using Campoverde.Application.Common.Models;
using Campoverde.Application.Features.Orders;
using Campoverde.Application.Features.Settings;
using Campoverde.Application.Features.Store;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Campoverde.Api.Controllers;

/// <summary>Lo único que se usa sin iniciar sesión.</summary>
[ApiController]
[AllowAnonymous]
[Route("api/v1/store")]
[Tags("Store")]
public class StoreController(IStoreCatalogService catalog, ISettingsService settings, IPublicOrderService orders) : ControllerBase
{
    [HttpGet("categories")]
    public async Task<IActionResult> Categories(CancellationToken cancellationToken) =>
        Ok(ApiResponse<IReadOnlyList<StoreCategoryDto>>.SuccessResponse(await catalog.CategoriesAsync(cancellationToken)));

    [HttpGet("products")]
    public async Task<IActionResult> Products([FromQuery] StoreQuery query, CancellationToken cancellationToken) =>
        Ok(ApiResponse<PagedResult<StoreProductListItemDto>>.SuccessResponse(await catalog.ProductsAsync(query, cancellationToken)));

    [HttpGet("products/{slug}")]
    public async Task<IActionResult> Product(string slug, CancellationToken cancellationToken) =>
        (await catalog.ProductAsync(slug, cancellationToken)).ToActionResult(this);

    [HttpGet("settings")]
    public async Task<IActionResult> Settings(CancellationToken cancellationToken) =>
        Ok(ApiResponse<StoreSettingsDto>.SuccessResponse(await settings.GetAsync(cancellationToken)));

    [HttpPost("orders")]
    [EnableRateLimiting(RateLimitingExtensions.Orders)]
    [Idempotent]
    public async Task<IActionResult> PlaceOrder(PlaceOrderRequest request, CancellationToken cancellationToken) =>
        (await orders.PlaceAsync(request, cancellationToken)).ToActionResult(this);

    [HttpGet("orders/{trackingKey}")]
    public async Task<IActionResult> Track(string trackingKey, CancellationToken cancellationToken) =>
        (await orders.TrackAsync(trackingKey, cancellationToken)).ToActionResult(this);
}
