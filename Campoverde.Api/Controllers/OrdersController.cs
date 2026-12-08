using Campoverde.Api.Extensions;
using Campoverde.Api.Filters;
using Campoverde.Application.Common.Models;
using Campoverde.Application.Features.Orders;
using Campoverde.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Campoverde.Api.Controllers;

[ApiController]
[Route("api/v1/admin/orders")]
[Authorize(Roles = RoleConstants.OrderManagers)]
[Tags("Orders")]
public class OrdersController(IOrderManagementService orders) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] OrderQuery query, CancellationToken cancellationToken) =>
        Ok(ApiResponse<PagedResult<OrderListItemDto>>.SuccessResponse(await orders.ListAsync(query, cancellationToken)));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        (await orders.GetAsync(id, cancellationToken)).ToActionResult(this);

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, UpdateOrderRequest request, CancellationToken cancellationToken) =>
        (await orders.UpdateAsync(id, request, cancellationToken)).ToActionResult(this);

    [HttpPost("{id:guid}/confirm")]
    [Idempotent]
    public Task<IActionResult> Confirm(Guid id, CancellationToken cancellationToken) => ActAsync(id, OrderAction.Confirm, cancellationToken);

    [HttpPost("{id:guid}/pay")]
    [Idempotent]
    public Task<IActionResult> Pay(Guid id, CancellationToken cancellationToken) => ActAsync(id, OrderAction.Pay, cancellationToken);

    [HttpPost("{id:guid}/deliver")]
    [Idempotent]
    public Task<IActionResult> Deliver(Guid id, CancellationToken cancellationToken) => ActAsync(id, OrderAction.Deliver, cancellationToken);

    [HttpPost("{id:guid}/cancel")]
    [Idempotent]
    public Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken) => ActAsync(id, OrderAction.Cancel, cancellationToken);

    [HttpPost("in-store")]
    [Idempotent]
    public async Task<IActionResult> SellInStore(InStoreSaleRequest request, CancellationToken cancellationToken) =>
        (await orders.SellInStoreAsync(request, cancellationToken)).ToActionResult(this);

    private async Task<IActionResult> ActAsync(Guid id, OrderAction action, CancellationToken cancellationToken) =>
        (await orders.ActAsync(id, action, cancellationToken)).ToActionResult(this);
}
