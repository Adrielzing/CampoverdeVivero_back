using Campoverde.Api.Extensions;
using Campoverde.Application.Common.Interfaces;
using Campoverde.Application.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.Text.RegularExpressions;

namespace Campoverde.Api.Controllers;

public sealed record StoreEventRequest(string Type, string? ProductSlug);

[ApiController]
[AllowAnonymous]
[Route("api/v1/store/events")]
[Tags("Store")]
public partial class StoreEventsController(IStoreEventSink sink, ILogger<StoreEventsController> logger) : ControllerBase
{
    private static readonly string[] Types = ["ProductView", "AddToCart", "WhatsAppClick"];

    [HttpPost]
    [EnableRateLimiting(RateLimitingExtensions.Events)]
    public async Task<IActionResult> Record(StoreEventRequest request, CancellationToken cancellationToken)
    {
        // Solo valores conocidos: nada de texto libre en la base de eventos.
        if (!Types.Contains(request.Type) || request.ProductSlug is { } slug && !Slug().IsMatch(slug))
        {
            return BadRequest(ApiResponse.FailureResponse("Evento no válido.", null, "Request.Invalid"));
        }

        try
        {
            await sink.WriteAsync(new StoreEvent(request.Type, request.ProductSlug, DateTimeOffset.UtcNow), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Store event lost {EventType}", request.Type);
        }

        return Ok(ApiResponse.SuccessResponse("OK"));
    }

    [GeneratedRegex("^[a-z0-9-]{1,140}$")]
    private static partial Regex Slug();
}
