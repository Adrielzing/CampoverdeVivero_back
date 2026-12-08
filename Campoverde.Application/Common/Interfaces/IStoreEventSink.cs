namespace Campoverde.Application.Common.Interfaces;

/// <summary>Interacción anónima con la tienda: sin IP, sin usuario y sin datos del cliente.</summary>
public sealed record StoreEvent(string Type, string? ProductSlug, DateTimeOffset OccurredAt);

public interface IStoreEventSink
{
    Task WriteAsync(StoreEvent entry, CancellationToken cancellationToken);
}
