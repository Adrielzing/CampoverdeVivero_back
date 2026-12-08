using System.Text;
using Campoverde.Api.Extensions;
using Campoverde.Api.Middlewares;
using Campoverde.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;
using Campoverde.Api.OpenApi;
using Campoverde.Application.Common.Models;
using Campoverde.Infrastructure.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace Campoverde.Api;

public static class DependencyInjection
{
    public static IServiceCollection AddApiServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
            options.AddOperationTransformer<AuthorizationResponsesTransformer>();
            options.AddOperationTransformer<OperationIdTransformer>();
        });
        services.AddHttpContextAccessor();
        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddProblemDetails();

        var jwtOptions = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>()
            ?? throw new InvalidOperationException("JwtSettings section is missing or invalid.");

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = jwtOptions.Issuer,
                    ValidAudience = jwtOptions.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SecretKey)),
                    ClockSkew = TimeSpan.Zero
                };
                options.Events = new JwtBearerEvents
                {
                    // Un usuario desactivado o con sesión revocada pierde el acceso al instante.
                    OnTokenValidated = async context =>
                    {
                        var db = context.HttpContext.RequestServices.GetRequiredService<IApplicationDbContext>();
                        var userId = context.Principal?.GetUserId();
                        var stamp = context.Principal?.FindFirst(CustomClaimTypes.SecurityStamp)?.Value;
                        if (userId is null || !await db.Users.AnyAsync(u =>
                                u.Id == userId && u.SecurityStamp == stamp && u.IsActive && !u.IsDeleted))
                        {
                            context.Fail("Session is no longer valid.");
                        }
                    },
                    OnChallenge = async context =>
                    {
                        context.HandleResponse();
                        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        await context.Response.WriteAsJsonAsync(
                            ApiResponse.FailureResponse("Tu sesión no es válida.", null, "Auth.InvalidToken"));
                    },
                    OnForbidden = async context =>
                    {
                        context.Response.StatusCode = StatusCodes.Status403Forbidden;
                        await context.Response.WriteAsJsonAsync(
                            ApiResponse.FailureResponse("No tienes permiso para esta acción.", null, "Auth.Forbidden"));
                    }
                };
            });

        services.AddAuthorization();
        services.AddRateLimiting(configuration);
        services.AddScoped<ICurrentUserService, CurrentUserService>();

        return services;
    }
}
