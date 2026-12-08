using Campoverde.Application.Common.Interfaces;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Campoverde.Infrastructure.Persistence.MongoDb;

public sealed class NullStoreEventSink : IStoreEventSink
{
    public Task WriteAsync(StoreEvent entry, CancellationToken cancellationToken) => Task.CompletedTask;
}

public sealed class MongoStoreEventSink(IMongoClient client, string databaseName) : IStoreEventSink
{
    private static readonly TimeSpan Retention = TimeSpan.FromDays(90);
    private readonly IMongoCollection<BsonDocument> _events =
        client.GetDatabase(databaseName).GetCollection<BsonDocument>("store_events");

    private bool _indexed;

    public async Task WriteAsync(StoreEvent entry, CancellationToken cancellationToken)
    {
        if (!_indexed)
        {
            // Mongo borra solo los eventos viejos.
            await _events.Indexes.CreateOneAsync(
                new CreateIndexModel<BsonDocument>(
                    Builders<BsonDocument>.IndexKeys.Ascending("occurredAt"),
                    new CreateIndexOptions { ExpireAfter = Retention }),
                cancellationToken: cancellationToken);
            _indexed = true;
        }

        await _events.InsertOneAsync(new BsonDocument
        {
            { "type", entry.Type },
            { "productSlug", entry.ProductSlug is null ? BsonNull.Value : new BsonString(entry.ProductSlug) },
            { "occurredAt", entry.OccurredAt.UtcDateTime },
        }, cancellationToken: cancellationToken);
    }
}
