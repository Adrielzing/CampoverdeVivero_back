using System.Net;
using System.Net.Http.Json;
using Campoverde.Domain.Constants;
using Microsoft.EntityFrameworkCore;
using static Campoverde.Tests.Integration.CatalogApiClient;
using static Campoverde.Tests.Integration.StoreApiClient;

namespace Campoverde.Tests.Integration;

[Collection(ApiCollection.Name)]
public class OrderTests(ApiFactory factory)
{
    private Task<int> OrdersOfAsync(Guid variantId) =>
        factory.WithDbAsync(db => db.Orders.CountAsync(o => o.Items.Any(i => i.VariantId == variantId)));

    private Task<int> StockAsync(Guid variantId) =>
        factory.WithDbAsync(db => db.ProductVariants.Where(v => v.Id == variantId).Select(v => v.Stock).SingleAsync());

    [Fact]
    public async Task ValidOrder_GetsACode_CopiesNameAndPrice_AndKeepsStock()
    {
        var plant = await factory.PublishAsync(stock: 5);

        var data = await (await factory.SendOrderAsync(OrderBody(Line(plant.VariantId, 2)))).DataAsync();

        Assert.Matches("^CV-\\d{4,}$", data.GetProperty("code").GetString()!);
        Assert.Equal(17.00m, data.GetProperty("subtotal").GetDecimal());
        var item = Assert.Single(data.GetProperty("items").EnumerateArray());
        Assert.Equal(plant.Name, item.GetProperty("productName").GetString());
        Assert.True(data.GetProperty("trackingKey").GetString()!.Length >= 32);
        Assert.Equal(5, await StockAsync(plant.VariantId));
    }

    [Fact]
    public async Task NotEnoughStock_IsRejected_AndNothingIsSaved()
    {
        var plant = await factory.PublishAsync(stock: 1);

        var response = await factory.SendOrderAsync(OrderBody(Line(plant.VariantId, 2)));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("Order.OutOfStock", await response.Content.ReadAsStringAsync());
        Assert.Equal(0, await OrdersOfAsync(plant.VariantId));
    }

    [Fact]
    public async Task RepeatedLines_AreAddedBeforeCheckingStock()
    {
        var plant = await factory.PublishAsync(stock: 3);

        var response = await factory.SendOrderAsync(OrderBody(Line(plant.VariantId, 2), Line(plant.VariantId, 2)));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task ChangedPrice_IsRejected_TellingTheNewPrice()
    {
        var plant = await factory.PublishAsync();

        var response = await factory.SendOrderAsync(OrderBody(Line(plant.VariantId, 1, 1.00m)));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync();
        Assert.Contains("Order.PriceChanged", text);
        Assert.Contains("8.50", text);
    }

    [Fact]
    public async Task HiddenPlant_CannotBeOrdered()
    {
        var plant = await factory.PublishAsync();
        var editor = (await factory.SignInAsync(RoleConstants.CatalogEditor)).Client;
        (await editor.PutAsJsonAsync($"{Admin}/products/{plant.ProductId}/active", new { isActive = false })).EnsureSuccessStatusCode();

        var response = await factory.SendOrderAsync(OrderBody(Line(plant.VariantId)));

        Assert.Contains("Order.Unavailable", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task SameKey_RepeatedAndSimultaneous_CreatesOneOrder()
    {
        var plant = await factory.PublishAsync();
        var key = Guid.NewGuid().ToString();
        var body = OrderBody(Line(plant.VariantId));

        var together = await Task.WhenAll(factory.SendOrderAsync(body, key), factory.SendOrderAsync(body, key));
        var later = await factory.SendOrderAsync(body, key);

        var codes = new List<string>();
        foreach (var response in together.Append(later))
        {
            codes.Add((await response.DataAsync()).GetProperty("code").GetString()!);
        }

        Assert.Single(codes.Distinct());
        Assert.Equal(1, await OrdersOfAsync(plant.VariantId));
    }

    [Theory]
    [InlineData("", "Delivery", "Centro", 1)]
    [InlineData("Ana", "Delivery", "", 1)]
    [InlineData("Ana", "Pickup", "", 0)]
    [InlineData("Ana", "Pickup", "", 101)]
    public async Task InvalidData_Returns400(string name, string delivery, string sector, int quantity)
    {
        var plant = await factory.PublishAsync(stock: 200);

        var response = await factory.SendOrderAsync(
            new { items = new[] { Line(plant.VariantId, quantity) }, customerName = name, delivery, sector });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task TooManyOrdersFromOneAddress_Get429()
    {
        var plant = await factory.PublishAsync(stock: 100);
        var ip = "10.9.9.9";
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 25; i++)
        {
            statuses.Add((await factory.SendOrderAsync(OrderBody(Line(plant.VariantId)), ip: ip)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[^1]);
    }

    [Fact]
    public async Task CustomerData_IsNeverLogged()
    {
        var plant = await factory.PublishAsync();
        var name = $"Cliente-{Guid.NewGuid():N}";

        (await factory.SendOrderAsync(new { items = new[] { Line(plant.VariantId) }, customerName = name, delivery = "Delivery", sector = name }))
            .EnsureSuccessStatusCode();

        Assert.DoesNotContain(factory.LogEvents, e => e.RenderMessage().Contains(name) || e.Properties.Values.Any(v => v.ToString().Contains(name)));
        Assert.DoesNotContain(factory.Audit.Entries, e => (e.After ?? "").Contains(name));
    }

    [Fact]
    public async Task Tracking_ShowsStatusAndHistory_WithoutStaffOrCustomerNames()
    {
        var plant = await factory.PublishAsync();
        var order = await factory.PlaceOrderAsync(plant.VariantId);
        var seller = (await factory.SignInAsync(RoleConstants.Sales)).Client;
        (await seller.ActAsync(order.Id, "confirm")).EnsureSuccessStatusCode();

        var tracking = await factory.PublicAsync($"orders/{order.Key}");

        Assert.Equal(order.Code, tracking.GetProperty("code").GetString());
        Assert.Equal("Confirmed", tracking.GetProperty("status").GetString());
        Assert.Equal(2, tracking.GetProperty("history").GetArrayLength());
        Assert.DoesNotContain("Persona de Prueba", tracking.GetRawText());
        Assert.DoesNotContain("María", tracking.GetRawText());
        Assert.Equal(HttpStatusCode.NotFound, (await factory.SecureClient().GetAsync($"{Store}/orders/no-existe")).StatusCode);
    }
}
