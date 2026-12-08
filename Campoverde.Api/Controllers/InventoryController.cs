using Campoverde.Api.Extensions;
using Campoverde.Api.Filters;
using Campoverde.Application.Features.Inventory;
using Campoverde.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Campoverde.Api.Controllers;

[ApiController]
[Route("api/v1/admin/variants/{id:guid}/stock-movements")]
[Authorize(Roles = RoleConstants.CatalogManagers)]
[Tags("Inventory")]
public class InventoryController(IInventoryService inventory) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> History(Guid id, CancellationToken cancellationToken) =>
        (await inventory.HistoryAsync(id, cancellationToken)).ToActionResult(this);

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Register(Guid id, StockMovementRequest request, CancellationToken cancellationToken) =>
        (await inventory.RegisterAsync(id, request, cancellationToken)).ToActionResult(this);
}
