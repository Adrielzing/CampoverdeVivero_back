using System.Security.Claims;
using Serilog;
using Serilog.Context;

namespace Campoverde.Api.Middlewares;

/// <summary>Agrega el usuario autenticado a cada línea de log de la petición y a su resumen.</summary>
public sealed class UserLogContextMiddleware(RequestDelegate next, IDiagnosticContext diagnostics)
{
    public const string LogPropertyName = "UserId";

    public async Task InvokeAsync(HttpContext context)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.User.FindFirstValue("sub");
        if (userId is null)
        {
            await next(context);
            return;
        }

        diagnostics.Set(LogPropertyName, userId);
        using (LogContext.PushProperty(LogPropertyName, userId))
        {
            await next(context);
        }
    }
}
