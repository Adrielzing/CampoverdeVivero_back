using Campoverde.Application.Common.Constants;
using Campoverde.Application.Common.Interfaces;
using Campoverde.Application.Features.Users;
using Campoverde.Infrastructure.Extensions;
using Campoverde.Infrastructure.Persistence;
using Campoverde.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Campoverde.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IValidateOptions<JwtOptions>, JwtOptionsValidator>();
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        var connectionString = configuration.GetConnectionString(ConfigurationConstants.ConnectionStrings.DefaultConnection);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException($"Connection string '{ConfigurationConstants.ConnectionStrings.DefaultConnection}' was not found.");
        }

        var dataSource = NpgsqlDataSource.Create(connectionString);
        services.AddSingleton(dataSource);

        services.AddDbContext<CampoverdeDbContext>(options =>
            options.UseNpgsql(dataSource).UseSnakeCaseNamingConvention());

        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<CampoverdeDbContext>());

        services.Scan(scan => scan
            .FromAssemblyOf<CampoverdeDbContext>()
            .AddClasses(classes => classes.AssignableTo<IScopedDependency>())
                .AsMatchingInterface()
                .WithScopedLifetime()
            .AddClasses(classes => classes.AssignableTo<ITransientDependency>())
                .AsMatchingInterface()
                .WithTransientLifetime()
            .AddClasses(classes => classes.AssignableTo<ISingletonDependency>())
                .AsMatchingInterface()
                .WithSingletonLifetime()
            .AddClasses(classes => classes.Where(type =>
                type.Name.EndsWith("Service") ||
                type.Name.EndsWith("Repository")))
                .AsMatchingInterface()
                .WithScopedLifetime());

        services.AddHostedService<IdempotencyCleanupService>();

        services.AddSingleton<ITokenService, TokenService>();
        services.AddSingleton<LoginAttemptLimiter>();
        services.AddScoped<IAdminBootstrapper, AdminBootstrapper>();

        services.AddScoped<IAuditLog, AuditLog>();

        services.AddSingleton<LocalFileStorage>();
        services.AddSingleton<IFileStorage>(sp => sp.GetRequiredService<LocalFileStorage>());

        services.AddMongoDb(configuration);

        return services;
    }
}
