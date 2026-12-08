using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Campoverde.Api.Extensions;
using Campoverde.Application.Common.Idempotency;
using Campoverde.Application.Common.Interfaces;
using Campoverde.Application.Common.Models;
using Campoverde.Domain.Errors;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Campoverde.Api.Filters;

[AttributeUsage(AttributeTargets.Method)]
public sealed class IdempotentAttribute : TypeFilterAttribute
{
    public const string HeaderName = "Idempotency-Key";
    public const string ReplayedHeader = "Idempotent-Replayed";
    public const int MaxKeyLength = 100;

    public IdempotentAttribute() : base(typeof(IdempotencyFilter))
    {
    }
}

/// <summary>
/// La clave se guarda en la misma transacción que la operación: o quedan las dos o ninguna.
/// Un duplicado simultáneo espera en el INSERT hasta que la primera petición termine.
/// </summary>
public sealed class IdempotencyFilter(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IOptions<JsonOptions> jsonOptions,
    ILogger<IdempotencyFilter> logger) : IAsyncActionFilter
{
    private readonly JsonSerializerOptions _json = jsonOptions.Value.JsonSerializerOptions;

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var http = context.HttpContext;
        var controller = (ControllerBase)context.Controller;
        var values = http.Request.Headers[IdempotentAttribute.HeaderName];
        var key = values.ToString().Trim();
        if (values.Count != 1 || key.Length is 0 or > IdempotentAttribute.MaxKeyLength)
        {
            context.Result = ResultExtensions.ToErrorActionResult(IdempotencyErrors.InvalidKey, controller);
            return;
        }

        var scope = http.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? http.User.FindFirstValue("sub") ?? "anon";
        var requestHash = await HashRequestAsync(context);

        await unitOfWork.BeginAsync(http.RequestAborted);
        var committed = false;
        try
        {
            int inserted;
            try
            {
                await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '5s'");
                inserted = await db.Database.ExecuteSqlAsync(
                    $"INSERT INTO idempotency_keys (scope, key, request_hash, created_at) VALUES ({scope}, {key}, {requestHash}, now()) ON CONFLICT DO NOTHING");
            }
            catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.LockNotAvailable)
            {
                context.Result = ResultExtensions.ToErrorActionResult(IdempotencyErrors.InProgress, controller);
                return;
            }

            if (inserted == 0)
            {
                context.Result = await ResolveDuplicateAsync(controller, scope, key, requestHash);
                return;
            }

            var executed = await next();
            if (executed.Exception is not null && !executed.ExceptionHandled)
            {
                return;
            }

            var status = (executed.Result as IStatusCodeActionResult)?.StatusCode ?? StatusCodes.Status200OK;
            if (status is < 200 or >= 300)
            {
                return;
            }

            var value = (executed.Result as ObjectResult)?.Value;
            var body = value is null ? null : JsonSerializer.Serialize(value, value.GetType(), _json);
            await db.IdempotencyRecords
                .Where(r => r.Scope == scope && r.Key == key)
                .ExecuteUpdateAsync(update => update
                    .SetProperty(r => r.StatusCode, status)
                    .SetProperty(r => r.Body, body));
            await unitOfWork.CommitAsync();
            committed = true;
        }
        finally
        {
            // Cualquier salida sin commit deja la base como estaba, clave incluida.
            if (!committed)
            {
                await unitOfWork.RollbackAsync();
            }
        }
    }

    private async Task<IActionResult> ResolveDuplicateAsync(ControllerBase controller, string scope, string key, string requestHash)
    {
        var existing = await db.IdempotencyRecords.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Scope == scope && r.Key == key);

        if (IdempotencyDecision.Decide(existing, requestHash) == IdempotencyOutcome.KeyReused)
        {
            return controller.StatusCode(
                StatusCodes.Status422UnprocessableEntity,
                ApiResponse.FailureResponse(IdempotencyErrors.KeyReused.Description, null, IdempotencyErrors.KeyReused.Code));
        }

        if (existing?.StatusCode is not { } status)
        {
            return ResultExtensions.ToErrorActionResult(IdempotencyErrors.InProgress, controller);
        }

        logger.LogInformation("Idempotent replay {Scope} {Key}", scope, key);
        controller.Response.Headers[IdempotentAttribute.ReplayedHeader] = "true";
        return existing.Body is null
            ? new StatusCodeResult(status)
            : new ContentResult { StatusCode = status, Content = existing.Body, ContentType = "application/json; charset=utf-8" };
    }

    private async Task<string> HashRequestAsync(ActionExecutingContext context)
    {
        var arguments = new SortedDictionary<string, object?>(StringComparer.Ordinal);
        foreach (var (name, value) in context.ActionArguments)
        {
            if (value is CancellationToken)
            {
                continue;
            }

            if (value is IFormFile file)
            {
                await using var stream = file.OpenReadStream();
                arguments[name] = Convert.ToHexString(await SHA256.HashDataAsync(stream));
                continue;
            }

            arguments[name] = value;
        }

        var request = context.HttpContext.Request;
        var payload = $"{request.Method} {request.Path}{request.QueryString}\n{JsonSerializer.Serialize(arguments, _json)}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));
    }
}
