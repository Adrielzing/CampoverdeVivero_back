using Campoverde.Api.Extensions;
using Campoverde.Api.Filters;
using Campoverde.Application.Common.Models;
using Campoverde.Application.Features.Auth;
using Campoverde.Domain.Common;
using Campoverde.Domain.Errors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Campoverde.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Tags("Authentication")]
public class AuthController(IAuthService auth) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingExtensions.Login)]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken cancellationToken) =>
        SessionResult(await auth.LoginAsync(request, cancellationToken));

    [HttpPost("refresh")]
    [AllowAnonymous]
    [AllowWhilePasswordChangeRequired]
    public async Task<IActionResult> Refresh(CancellationToken cancellationToken)
    {
        if (RefreshCookie.Read(Request) is not { } token)
        {
            return ResultExtensions.ToErrorActionResult<LoginResponse>(AuthErrors.InvalidToken, this);
        }

        var result = await auth.RefreshAsync(token, cancellationToken);
        if (result.IsFailure)
        {
            RefreshCookie.Clear(Response);
        }

        return SessionResult(result);
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    [AllowWhilePasswordChangeRequired]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await auth.LogoutAsync(RefreshCookie.Read(Request), cancellationToken);
        RefreshCookie.Clear(Response);
        return NoContent();
    }

    [HttpGet("me")]
    [Authorize]
    [AllowWhilePasswordChangeRequired]
    public async Task<IActionResult> Me(CancellationToken cancellationToken) =>
        (await auth.GetCurrentUserAsync(User.GetUserId()!.Value, cancellationToken)).ToActionResult(this);

    [HttpPost("change-password")]
    [Authorize]
    [AllowWhilePasswordChangeRequired]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken cancellationToken) =>
        SessionResult(await auth.ChangePasswordAsync(User.GetUserId()!.Value, request, cancellationToken));

    private IActionResult SessionResult(Result<AuthSession> result)
    {
        if (result.IsFailure)
        {
            return ResultExtensions.ToErrorActionResult<LoginResponse>(result.Error, this);
        }

        RefreshCookie.Set(Response, result.Value);
        return Ok(ApiResponse<LoginResponse>.SuccessResponse(result.Value.Response));
    }
}
