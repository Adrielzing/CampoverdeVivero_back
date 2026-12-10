using System.Net;
using Campoverde.Domain.Constants;
using static Campoverde.Tests.Integration.StoreApiClient;

namespace Campoverde.Tests.Integration;

[Collection(ApiCollection.Name)]
public class OrderLocationTests(ApiFactory factory)
{
    private static object Body(Guid variantId, double? latitude, double? longitude, string delivery = "Delivery") =>
        new { items = new[] { Line(variantId) }, customerName = "Ana", delivery, sector = "Centro", latitude, longitude };

    private async Task<(double?, double?)> SavedAsync(HttpResponseMessage response)
    {
        var number = long.Parse((await response.DataAsync()).GetProperty("code").GetString()![3..]);
        return await factory.WithDbAsync(db => Task.FromResult(
            db.Orders.Where(o => o.Number == number).Select(o => new { o.Latitude, o.Longitude }).AsEnumerable()
                .Select(o => (o.Latitude, o.Longitude)).Single()));
    }

    [Fact]
    public async Task Location_IsSaved_AndShownToStaffOnly()
    {
        var plant = await factory.PublishAsync();

        var response = await factory.SendOrderAsync(Body(plant.VariantId, -2.145678, -79.891234));
        var data = await response.DataAsync();

        var number = long.Parse(data.GetProperty("code").GetString()![3..]);
        var id = await factory.WithDbAsync(db => Task.FromResult(db.Orders.Where(o => o.Number == number).Select(o => o.Id).Single()));
        var staff = (await factory.SignInAsync(RoleConstants.Sales)).Client;
        var detail = await (await staff.GetAsync($"{Orders}/{id}")).DataAsync();
        Assert.Equal(-2.145678, detail.GetProperty("latitude").GetDouble());
        Assert.Equal(-79.891234, detail.GetProperty("longitude").GetDouble());

        var tracking = await factory.PublicAsync($"orders/{data.GetProperty("trackingKey").GetString()}");
        Assert.False(tracking.TryGetProperty("latitude", out _));
    }

    [Fact]
    public async Task Location_IsOptional()
    {
        var plant = await factory.PublishAsync();

        var response = await factory.SendOrderAsync(Body(plant.VariantId, null, null));

        Assert.Equal((null, null), await SavedAsync(response));
    }

    [Fact]
    public async Task Location_IsIgnored_ForPickup()
    {
        var plant = await factory.PublishAsync();

        var response = await factory.SendOrderAsync(Body(plant.VariantId, -2.1, -79.9, "Pickup"));

        Assert.Equal((null, null), await SavedAsync(response));
    }

    [Theory]
    [InlineData(91d, 0d)]
    [InlineData(0d, 181d)]
    [InlineData(-2.1, null)]
    [InlineData(null, -79.9)]
    public async Task ImpossibleOrHalfLocation_Returns400(double? latitude, double? longitude)
    {
        var plant = await factory.PublishAsync();

        var response = await factory.SendOrderAsync(Body(plant.VariantId, latitude, longitude));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
