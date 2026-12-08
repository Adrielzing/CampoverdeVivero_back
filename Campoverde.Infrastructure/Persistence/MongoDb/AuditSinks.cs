using Campoverde.Application.Common.Interfaces;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Campoverde.Infrastructure.Persistence.MongoDb;

public sealed class NullAuditSink : IAuditSink
{
    public Task WriteAsync(IReadOnlyList<AuditEntry> entries, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task WriteAsync(SecurityEntry entry, CancellationToken cancellationToken) => Task.CompletedTask;
}

public sealed class MongoAuditSink(IMongoClient client, string databaseName) : IAuditSink
{
    private readonly IMongoDatabase _database = client.GetDatabase(databaseName);

    public Task WriteAsync(IReadOnlyList<AuditEntry> entries, CancellationToken cancellationToken) =>
        _database.GetCollection<BsonDocument>("audit_log").InsertManyAsync(entries.Select(e => new BsonDocument
        {
            { "action", e.Action },
            { "entity", e.Entity },
            { "entityId", e.EntityId.ToString() },
            { "userId", Text(e.UserId?.ToString()) },
            { "traceId", Text(e.TraceId) },
            { "occurredAt", e.OccurredAt.UtcDateTime },
            { "before", Document(e.Before) },
            { "after", Document(e.After) },
        }), cancellationToken: cancellationToken);

    public Task WriteAsync(SecurityEntry entry, CancellationToken cancellationToken) =>
        _database.GetCollection<BsonDocument>("security_events").InsertOneAsync(new BsonDocument
        {
            { "eventType", entry.EventType },
            { "userId", Text(entry.UserId?.ToString()) },
            { "outcome", entry.Outcome },
            { "ip", Text(entry.Ip) },
            { "occurredAt", entry.OccurredAt.UtcDateTime },
        }, cancellationToken: cancellationToken);

    private static BsonValue Text(string? value) => value is null ? BsonNull.Value : new BsonString(value);

    private static BsonValue Document(string? json) => json is null ? BsonNull.Value : BsonDocument.Parse(json);
}
