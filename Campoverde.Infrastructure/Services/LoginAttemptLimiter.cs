using System.Collections.Concurrent;

namespace Campoverde.Infrastructure.Services;

/// <summary>5 fallos por correo e IP en 15 minutos. En memoria: vale para una sola instancia de la API.</summary>
public sealed class LoginAttemptLimiter
{
    private const int MaxFailures = 5;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(15);
    private readonly ConcurrentDictionary<string, (int Count, DateTimeOffset Since)> _failures = new();

    public TimeSpan? RetryAfter(string key)
    {
        if (!_failures.TryGetValue(key, out var entry))
        {
            return null;
        }

        var left = entry.Since + Window - DateTimeOffset.UtcNow;
        return left > TimeSpan.Zero && entry.Count >= MaxFailures ? left : null;
    }

    public void RegisterFailure(string key)
    {
        var now = DateTimeOffset.UtcNow;
        _failures.AddOrUpdate(key, (1, now), (_, e) => now - e.Since > Window ? (1, now) : (e.Count + 1, e.Since));
    }

    public void Reset(string key) => _failures.TryRemove(key, out _);
}
