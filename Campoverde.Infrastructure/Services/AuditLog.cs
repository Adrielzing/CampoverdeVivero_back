using System.Text.Json;
using Campoverde.Application.Common.Interfaces;
using Campoverde.Application.Common.Tracing;
using Microsoft.Extensions.Logging;

namespace Campoverde.Infrastructure.Services;

public sealed class AuditLog(IAuditSink sink, ICurrentUserService currentUser, ILogger<AuditLog> logger) : IAuditLog
{
    private static readonly TimeSpan WriteTimeout = TimeSpan.FromSeconds(2);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly List<AuditEntry> _pending = [];

    public void Add(string action, string entity, Guid entityId, object? before, object? after) =>
        _pending.Add(new AuditEntry(action, entity, entityId, currentUser.UserId, RequestTrace.CurrentId, DateTimeOffset.UtcNow,
            before is null ? null : JsonSerializer.Serialize(before, Json),
            after is null ? null : JsonSerializer.Serialize(after, Json)));

    public async Task FlushAsync()
    {
        if (_pending.Count == 0)
        {
            return;
        }

        var entries = _pending.ToArray();
        _pending.Clear();
        try
        {
            using var timeout = new CancellationTokenSource(WriteTimeout);
            await sink.WriteAsync(entries, timeout.Token);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Audit entries could not be stored ({Count}); the operation itself succeeded.", entries.Length);
        }
    }
}
