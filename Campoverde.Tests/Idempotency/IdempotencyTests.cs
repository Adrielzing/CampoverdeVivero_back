using System.Net;
using System.Net.Http.Json;
using Campoverde.Api.Filters;
using Campoverde.Domain.Entities;
using Campoverde.Infrastructure.Persistence;
using Campoverde.Tests.Integration;
using Microsoft.EntityFrameworkCore;

namespace Campoverde.Tests.Idempotency;

[Collection(ApiCollection.Name)]
public class IdempotencyTests(ApiFactory factory)
{
    private const string Url = "/api/v1/test/probe";

    private readonly HttpClient _client = factory.CreateClient();
    private readonly string _name = $"probe-{Guid.NewGuid():N}";

    private Task<HttpResponseMessage> PostAsync(string? key, bool fail = false, string? name = null)
    {
        var message = new HttpRequestMessage(HttpMethod.Post, Url)
        {
            Content = JsonContent.Create(new ProbeRequest(name ?? _name, fail)),
        };
        if (key is not null)
        {
            message.Headers.Add(IdempotentAttribute.HeaderName, key);
        }

        return _client.SendAsync(message);
    }

    private Task<int> RowsAsync() => factory.WithDbAsync(db => db.Categories.CountAsync(c => c.Name == _name));

    private static string NewKey() => Guid.NewGuid().ToString();

    [Fact]
    public async Task SameKey_ReplaysAndExecutesOnce()
    {
        var key = NewKey();
        var first = await PostAsync(key);
        var second = await PostAsync(key);

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(await first.Content.ReadAsStringAsync(), await second.Content.ReadAsStringAsync());
        Assert.False(first.Headers.Contains(IdempotentAttribute.ReplayedHeader));
        Assert.Equal("true", second.Headers.GetValues(IdempotentAttribute.ReplayedHeader).Single());
        Assert.Equal(1, await RowsAsync());
    }

    [Fact]
    public async Task TenConcurrentRequests_CreateOneRow()
    {
        var key = NewKey();

        var responses = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => PostAsync(key)));

        Assert.All(responses, r => Assert.Contains(r.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }));
        Assert.Equal(1, await RowsAsync());
    }

    [Fact]
    public async Task SameKeyDifferentBody_Returns422()
    {
        var key = NewKey();
        await PostAsync(key);

        var response = await PostAsync(key, name: _name + "-other");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Contains("Idempotency.KeyReused", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task MissingKey_Returns400AndDoesNothing(string? key)
    {
        var response = await PostAsync(key);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, await RowsAsync());
    }

    [Fact]
    public async Task FailedAction_ReleasesKeyAndRollsBack()
    {
        var key = NewKey();

        var failed = await PostAsync(key, fail: true);
        Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
        Assert.Equal(0, await RowsAsync());

        var retry = await PostAsync(key);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.Equal(1, await RowsAsync());
    }

    [Fact]
    public async Task Cleanup_RemovesOnlyExpiredKeys()
    {
        var now = DateTimeOffset.UtcNow;
        var old = NewKey();
        var recent = NewKey();
        await factory.WithDbAsync(db =>
        {
            db.IdempotencyRecords.Add(new IdempotencyRecord { Scope = "anon", Key = old, RequestHash = "h", CreatedAt = now.AddHours(-25) });
            db.IdempotencyRecords.Add(new IdempotencyRecord { Scope = "anon", Key = recent, RequestHash = "h", CreatedAt = now.AddHours(-23) });
            return db.SaveChangesAsync();
        });

        await factory.WithDbAsync(db => IdempotencyCleanupService.CleanupAsync(db, now, CancellationToken.None));

        var left = await factory.WithDbAsync(db =>
            db.IdempotencyRecords.Where(r => r.Key == old || r.Key == recent).Select(r => r.Key).ToListAsync());
        Assert.Equal([recent], left);
    }
}
