using Campoverde.Application.Common.Models;
using Campoverde.Domain.Errors;
using Campoverde.Infrastructure.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Campoverde.Api.Filters;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class AllowWhilePasswordChangeRequiredAttribute : Attribute;

/// <summary>Con contraseña temporal solo se puede usar lo marcado como permitido.</summary>
public sealed class PasswordChangeRequiredFilter : IAuthorizationFilter
{
    public void OnAuthorization(AuthorizationFilterContext context)
    {
        if (!context.HttpContext.User.HasClaim(CustomClaimTypes.MustChangePassword, "true")
            || context.ActionDescriptor.EndpointMetadata.OfType<AllowWhilePasswordChangeRequiredAttribute>().Any())
        {
            return;
        }

        var error = AuthErrors.PasswordChangeRequired;
        context.Result = new ObjectResult(ApiResponse.FailureResponse(error.Description, null, error.Code))
        {
            StatusCode = StatusCodes.Status403Forbidden,
        };
    }
}
