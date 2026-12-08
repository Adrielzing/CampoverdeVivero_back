using Campoverde.Application.Common.Interfaces;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;

namespace Campoverde.Api.Filters;

/// <summary>Filtro global: envuelve a [Idempotent], así que escribe la bitácora después del commit.</summary>
public sealed class AuditFlushFilter(IAuditLog audit) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var executed = await next();
        var status = (executed.Result as IStatusCodeActionResult)?.StatusCode ?? StatusCodes.Status200OK;
        var failed = executed.Exception is not null && !executed.ExceptionHandled;
        if (!failed && status is >= 200 and < 300
            && !context.HttpContext.Response.Headers.ContainsKey(IdempotentAttribute.ReplayedHeader))
        {
            await audit.FlushAsync();
        }
    }
}
