namespace Campoverde.Application.Common.Interfaces;

/// <summary>Entrada de bitácora. Before y After son JSON.</summary>
public sealed record AuditEntry(
    string Action, string Entity, Guid EntityId, Guid? UserId, string? TraceId, DateTimeOffset OccurredAt, string? Before, string? After);

public sealed record SecurityEntry(string EventType, Guid? UserId, string Outcome, string? Ip, DateTimeOffset OccurredAt);

public interface IAuditSink
{
    Task WriteAsync(IReadOnlyList<AuditEntry> entries, CancellationToken cancellationToken);

    Task WriteAsync(SecurityEntry entry, CancellationToken cancellationToken);
}

public interface IAuditLog
{
    /// <summary>Solo acumula; se guarda cuando la operación ya quedó confirmada.</summary>
    void Add(string action, string entity, Guid entityId, object? before, object? after);

    Task FlushAsync();
}
