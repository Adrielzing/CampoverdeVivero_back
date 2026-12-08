using Campoverde.Api.Extensions;
using Campoverde.Application.Common.Models;
using Campoverde.Application.Features.Users;
using Campoverde.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Campoverde.Api.Controllers;

// Sin [Idempotent]: guardar la respuesta dejaría la contraseña temporal en claro en la base.
// El correo único impide duplicar un usuario.
[ApiController]
[Route("api/v1/admin/users")]
[Authorize(Roles = RoleConstants.Admin)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Tags("Users")]
public class UsersController(IUserService users) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        Ok(ApiResponse<IReadOnlyList<UserDto>>.SuccessResponse(await users.ListAsync(cancellationToken)));

    [HttpPost]
    public async Task<IActionResult> Create(CreateUserRequest request, CancellationToken cancellationToken) =>
        (await users.CreateAsync(request, cancellationToken)).ToActionResult(this);

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, UpdateUserRequest request, CancellationToken cancellationToken) =>
        (await users.UpdateAsync(id, request, cancellationToken)).ToActionResult(this);

    [HttpPost("{id:guid}/reset-password")]
    public async Task<IActionResult> ResetPassword(Guid id, CancellationToken cancellationToken) =>
        (await users.ResetPasswordAsync(id, cancellationToken)).ToActionResult(this);
}
