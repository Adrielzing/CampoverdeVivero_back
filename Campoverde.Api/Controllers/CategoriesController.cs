using Campoverde.Api.Extensions;
using Campoverde.Api.Filters;
using Campoverde.Application.Common.Models;
using Campoverde.Application.Features.Categories;
using Campoverde.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Campoverde.Api.Controllers;

[ApiController]
[Route("api/v1/admin/categories")]
[Authorize(Roles = RoleConstants.CatalogManagers)]
[Tags("Categories")]
public class CategoriesController(ICategoryService categories) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        Ok(ApiResponse<IReadOnlyList<CategoryDto>>.SuccessResponse(await categories.ListAsync(cancellationToken)));

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(SaveCategoryRequest request, CancellationToken cancellationToken) =>
        (await categories.CreateAsync(request, cancellationToken)).ToActionResult(this);

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, SaveCategoryRequest request, CancellationToken cancellationToken) =>
        (await categories.UpdateAsync(id, request, cancellationToken)).ToActionResult(this);
}
