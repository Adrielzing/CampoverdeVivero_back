using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Campoverde.Infrastructure.Persistence;

/// <summary>Borra cada hora las claves de idempotencia con más de 24 horas.</summary>
public sealed class IdempotencyCleanupService(IServiceScopeFactory scopes, ILogger<IdempotencyCleanupService> logger)
    : BackgroundService
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(24);

    public static Task<int> CleanupAsync(CampoverdeDbContext db, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var limit = now - Lifetime;
        return db.IdempotencyRecords.Where(r => r.CreatedAt < limit).ExecuteDeleteAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<CampoverdeDbContext>();
                var removed = await CleanupAsync(db, DateTimeOffset.UtcNow, stoppingToken);
                logger.LogInformation("Removed {Count} expired idempotency keys.", removed);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Idempotency cleanup failed.");
            }
        }
    }
}
