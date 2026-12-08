using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Builder;
using System.Collections.Concurrent;
using Microsoft.AspNetCore.Hosting;
using Campoverde.Application.Common.Interfaces;
using Campoverde.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using Serilog.Events;
using Testcontainers.PostgreSql;

namespace Campoverde.Tests.Integration;

/// <summary>API real contra un PostgreSQL desechable, sin MongoDB.</summary>
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16-alpine").Build();
    private readonly MemorySink _sink = new();

    /// <summary>TestServer no tiene IP de conexión: las pruebas la indican con esta cabecera.</summary>
    public const string RemoteIpHeader = "X-Test-Remote-Ip";

    public const string TrustedProxy = "10.10.0.1";

    public RecordingAuditSink Audit { get; } = new();

    public RecordingStoreEventSink StoreEvents { get; } = new();

    public string StoragePath { get; } = Path.Combine(Path.GetTempPath(), $"campoverde-tests-{Guid.NewGuid():N}");

    public string AdminConnectionString => _postgres.GetConnectionString();

    public IReadOnlyList<LogEvent> LogEvents => _sink.Events.ToArray();

    public virtual async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        await WithDbAsync(db => db.Database.MigrateAsync());
    }

    public async Task WithDbAsync(Func<CampoverdeDbContext, Task> work)
    {
        await using var scope = Services.CreateAsyncScope();
        await work(scope.ServiceProvider.GetRequiredService<CampoverdeDbContext>());
    }

    public async Task<T> WithDbAsync<T>(Func<CampoverdeDbContext, Task<T>> work)
    {
        await using var scope = Services.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<CampoverdeDbContext>());
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
        if (Directory.Exists(StoragePath))
        {
            Directory.Delete(StoragePath, recursive: true);
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", _postgres.GetConnectionString());
        builder.UseSetting("JwtSettings:SecretKey", Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(48)));
        builder.UseSetting("Cors:AllowedOrigins:0", "http://localhost:4200");
        builder.UseSetting("Storage:RootPath", StoragePath);
        builder.UseSetting("OrderThrottling:MaxPerIpPerMinute", "20");
        builder.UseSetting("ForwardedHeaders:KnownProxies:0", TrustedProxy);
        builder.ConfigureServices(services => services.AddSingleton<IStartupFilter, RemoteIpFilter>());
        builder.UseSetting("LoginThrottling:MaxRequestsPerIpPerMinute", "100000");
        builder.ConfigureServices(services =>
        {
            services.AddSingleton<ILogEventSink>(_sink);
            services.AddSingleton<IAuditSink>(Audit);
            services.AddSingleton<IStoreEventSink>(StoreEvents);
            services.AddControllers().AddApplicationPart(typeof(ApiFactory).Assembly);
        });
    }

    private sealed class MemorySink : ILogEventSink
    {
        public ConcurrentQueue<LogEvent> Events { get; } = new();

        public void Emit(LogEvent logEvent) => Events.Enqueue(logEvent);
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "api";
}

internal sealed class RemoteIpFilter : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use((context, following) =>
        {
            if (context.Request.Headers.TryGetValue(ApiFactory.RemoteIpHeader, out var ip))
            {
                context.Connection.RemoteIpAddress = System.Net.IPAddress.Parse(ip.ToString());
            }

            return following(context);
        });
        next(app);
    };
}
