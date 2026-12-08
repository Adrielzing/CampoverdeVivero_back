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

    public RecordingAuditSink Audit { get; } = new();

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
        builder.UseSetting("LoginThrottling:MaxRequestsPerIpPerMinute", "100000");
        builder.ConfigureServices(services =>
        {
            services.AddSingleton<ILogEventSink>(_sink);
            services.AddSingleton<IAuditSink>(Audit);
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
