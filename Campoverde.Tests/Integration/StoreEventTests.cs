using System.Net;
using System.Net.Http.Json;
using static Campoverde.Tests.Integration.StoreApiClient;

namespace Campoverde.Tests.Integration;

[Collection(ApiCollection.Name)]
public class StoreEventTests(ApiFactory factory)
{
    private Task<HttpResponseMessage> SendAsync(object body) => factory.SecureClient().PostAsJsonAsync($"{Store}/events", body);

    [Fact]
    public async Task Event_IsStored_WithOnlyTypeProductAndTime()
    {
        var slug = $"planta-{Guid.NewGuid():N}";

        var response = await SendAsync(new { type = "AddToCart", productSlug = slug });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var stored = Assert.Single(factory.StoreEvents.Entries, e => e.ProductSlug == slug);
        Assert.Equal("AddToCart", stored.Type);
        Assert.Equal(["OccurredAt", "ProductSlug", "Type"], stored.GetType().GetProperties().Select(p => p.Name).Order());
    }

    [Theory]
    [InlineData("Otro", "x")]
    [InlineData("ProductView", "con espacios y <b>")]
    public async Task UnknownTypeOrOddSlug_Returns400(string type, string slug)
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(new { type, productSlug = slug })).StatusCode);
    }

    [Fact]
    public async Task EventStoreDown_DoesNotFailTheVisitor()
    {
        var response = await SendAsync(new { type = "ProductView", productSlug = RecordingStoreEventSink.Failing });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
