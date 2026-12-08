using System.Threading.RateLimiting;
using Campoverde.Application.Common.Models;
using Microsoft.AspNetCore.RateLimiting;

namespace Campoverde.Api.Extensions;

public static class RateLimitingExtensions
{
    public const string Login = "login";

    public static IServiceCollection AddRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        var perMinute = configuration.GetValue("LoginThrottling:MaxRequestsPerIpPerMinute", 30);
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, cancellationToken) =>
                await context.HttpContext.Response.WriteAsJsonAsync(
                    ApiResponse.FailureResponse("Demasiados intentos. Espera un momento.", null, "RateLimit.Exceeded"),
                    cancellationToken);
            options.AddPolicy(Login, http => RateLimitPartition.GetFixedWindowLimiter(
                http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = perMinute, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
        });
        return services;
    }
}
