using System.Collections.Concurrent;
using Campoverde.Application.Common.Interfaces;

namespace Campoverde.Tests;

public sealed class RecordingAuditSink : IAuditSink
{
    public ConcurrentQueue<AuditEntry> Entries { get; } = new();

    public ConcurrentQueue<SecurityEntry> Security { get; } = new();

    /// <summary>Simula una base de bitácora caída para las entradas de este nombre.</summary>
    public string? FailWhenAfterContains { get; set; }

    public Task WriteAsync(IReadOnlyList<AuditEntry> entries, CancellationToken cancellationToken)
    {
        if (FailWhenAfterContains is { } marker && entries.Any(e => e.After?.Contains(marker) == true))
        {
            throw new TimeoutException("audit store down");
        }

        foreach (var entry in entries)
        {
            Entries.Enqueue(entry);
        }

        return Task.CompletedTask;
    }

    public Task WriteAsync(SecurityEntry entry, CancellationToken cancellationToken)
    {
        Security.Enqueue(entry);
        return Task.CompletedTask;
    }
}
