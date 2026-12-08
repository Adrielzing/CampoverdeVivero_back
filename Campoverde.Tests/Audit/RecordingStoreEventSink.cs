using System.Collections.Concurrent;
using Campoverde.Application.Common.Interfaces;

namespace Campoverde.Tests;

public sealed class RecordingStoreEventSink : IStoreEventSink
{
    public const string Failing = "falla";

    public ConcurrentQueue<StoreEvent> Entries { get; } = new();

    public Task WriteAsync(StoreEvent entry, CancellationToken cancellationToken)
    {
        if (entry.ProductSlug == Failing)
        {
            throw new TimeoutException("event store down");
        }

        Entries.Enqueue(entry);
        return Task.CompletedTask;
    }
}
