using Campoverde.Api.Filters;
using Campoverde.Application.Common.Interfaces;
using Campoverde.Application.Common.Models;
using Campoverde.Domain.Entities;
using Microsoft.AspNetCore.Mvc;

namespace Campoverde.Tests.Idempotency;

public sealed record ProbeRequest(string Name, bool Fail = false);

/// <summary>Endpoint solo de pruebas: inserta una categoría dentro de una operación idempotente.</summary>
[ApiController]
[Route("api/v1/test/probe")]
public class ProbeController(IApplicationDbContext db, IAuditLog audit) : ControllerBase
{
    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(ProbeRequest request, CancellationToken cancellationToken)
    {
        var category = new Category { Name = request.Name, Slug = $"{request.Name}-{Guid.NewGuid():N}" };
        db.Categories.Add(category);
        await db.SaveChangesAsync(cancellationToken);
        audit.Add("create", "probe", category.Id, null, new { category.Name });
        if (request.Fail)
        {
            throw new InvalidOperationException("boom");
        }

        return Ok(ApiResponse<Guid>.SuccessResponse(category.Id));
    }
}
