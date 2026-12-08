using Campoverde.Api.Extensions;
using Campoverde.Application.Features.Settings;
using Campoverde.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Campoverde.Api.Controllers;

[ApiController]
[Route("api/v1/admin/settings")]
[Authorize(Roles = RoleConstants.Admin)]
[Tags("Settings")]
public class SettingsController(ISettingsService settings) : ControllerBase
{
    [HttpPut]
    public async Task<IActionResult> Save(StoreSettingsDto request, CancellationToken cancellationToken) =>
        (await settings.SaveAsync(request, cancellationToken)).ToActionResult(this);
}
