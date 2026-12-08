using System.Net;
using System.Net.Http.Json;
using Campoverde.Domain.Constants;
using Campoverde.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using static Campoverde.Tests.Integration.CatalogApiClient;
using static Campoverde.Tests.Integration.StoreApiClient;

namespace Campoverde.Tests.Integration;

[Collection(ApiCollection.Name)]
public class OrderManagementTests(ApiFactory factory)
{
    private async Task<HttpClient> SellerAsync() => (await factory.SignInAsync(RoleConstants.Sales)).Client;

    private Task<int> StockAsync(Guid variantId) =>
        factory.WithDbAsync(db => db.ProductVariants.Where(v => v.Id == variantId).Select(v => v.Stock).SingleAsync());

    private Task<int> MovementsAsync(Guid variantId, StockReason reason) =>
        factory.WithDbAsync(db => db.StockMovements.CountAsync(m => m.VariantId == variantId && m.Reason == reason));

    private Task<OrderStatus> StatusAsync(Guid id) =>
        factory.WithDbAsync(db => db.Orders.Where(o => o.Id == id).Select(o => o.Status).SingleAsync());

    [Fact]
    public async Task ConfirmTwice_EvenAtOnceAndWithDifferentKeys_DeductsOnce()
    {
        var plant = await factory.PublishAsync(stock: 5);
        var order = await factory.PlaceOrderAsync(plant.VariantId, 2);
        var seller = await SellerAsync();

        var responses = await Task.WhenAll(seller.ActAsync(order.Id, "confirm"), seller.ActAsync(order.Id, "confirm"));

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], responses.Select(r => r.StatusCode).Order());
        Assert.Equal(3, await StockAsync(plant.VariantId));
        Assert.Equal(1, await MovementsAsync(plant.VariantId, StockReason.Sale));
    }

    [Fact]
    public async Task TwoOrdersForTheLastUnit_ConfirmOnlyOne()
    {
        var plant = await factory.PublishAsync(stock: 1);
        var first = await factory.PlaceOrderAsync(plant.VariantId);
        var second = await factory.PlaceOrderAsync(plant.VariantId);
        var seller = await SellerAsync();

        var responses = await Task.WhenAll(seller.ActAsync(first.Id, "confirm"), seller.ActAsync(second.Id, "confirm"));

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], responses.Select(r => r.StatusCode).Order());
        Assert.Equal(0, await StockAsync(plant.VariantId));
        var statuses = new[] { await StatusAsync(first.Id), await StatusAsync(second.Id) };
        Assert.Contains(OrderStatus.New, statuses);
        Assert.Contains(OrderStatus.Confirmed, statuses);
    }

    [Fact]
    public async Task Cancel_ReturnsStockOnce_AndNothingForANewOrder()
    {
        var plant = await factory.PublishAsync(stock: 5);
        var confirmed = await factory.PlaceOrderAsync(plant.VariantId, 2);
        var untouched = await factory.PlaceOrderAsync(plant.VariantId, 1);
        var seller = await SellerAsync();
        (await seller.ActAsync(confirmed.Id, "confirm")).EnsureSuccessStatusCode();
        var key = Guid.NewGuid().ToString();

        (await seller.ActAsync(confirmed.Id, "cancel", key)).EnsureSuccessStatusCode();
        (await seller.ActAsync(confirmed.Id, "cancel", key)).EnsureSuccessStatusCode();
        var again = await seller.ActAsync(confirmed.Id, "cancel");
        (await seller.ActAsync(untouched.Id, "cancel")).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal(5, await StockAsync(plant.VariantId));
        Assert.Equal(1, await MovementsAsync(plant.VariantId, StockReason.Return));
    }

    [Fact]
    public async Task FullFlow_RecordsWhoAndWhen_AndRejectsSkippingSteps()
    {
        var plant = await factory.PublishAsync();
        var order = await factory.PlaceOrderAsync(plant.VariantId);
        var seller = await SellerAsync();

        Assert.Equal(HttpStatusCode.Conflict, (await seller.ActAsync(order.Id, "pay")).StatusCode);
        foreach (var action in new[] { "confirm", "pay", "deliver" })
        {
            (await seller.ActAsync(order.Id, action)).EnsureSuccessStatusCode();
        }

        Assert.Equal(HttpStatusCode.Conflict, (await seller.ActAsync(order.Id, "cancel")).StatusCode);
        var detail = await (await seller.GetAsync($"{Orders}/{order.Id}")).DataAsync();
        var history = detail.GetProperty("history").EnumerateArray().ToList();
        Assert.Equal(["New", "Confirmed", "Paid", "Delivered"], history.Select(h => h.GetProperty("status").GetString()));
        Assert.All(history.Skip(1), h => Assert.Equal("Persona de Prueba", h.GetProperty("userName").GetString()));
    }

    [Fact]
    public async Task PhoneAndShipping_AreSaved_AndTheTotalIncludesShipping()
    {
        var plant = await factory.PublishAsync();
        var order = await factory.PlaceOrderAsync(plant.VariantId);
        var seller = await SellerAsync();

        (await seller.PutAsJsonAsync($"{Orders}/{order.Id}", new { phone = "0991234567", shippingCost = 2.50m })).EnsureSuccessStatusCode();

        var detail = await (await seller.GetAsync($"{Orders}/{order.Id}")).DataAsync();
        Assert.Equal("0991234567", detail.GetProperty("phone").GetString());
        Assert.Equal(11.00m, detail.GetProperty("total").GetDecimal());
        var list = await (await seller.GetAsync($"{Orders}?search={order.Code}")).DataAsync();
        Assert.Equal(1, list.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task InStoreSale_DeductsStockOnce_EvenWhenRepeated()
    {
        var plant = await factory.PublishAsync(stock: 4);
        var seller = await SellerAsync();
        var key = Guid.NewGuid().ToString();
        var body = new { items = new[] { new { variantId = plant.VariantId, quantity = 3 } } };

        var first = await (await seller.PostKeyedAsync($"{Orders}/in-store", body, key)).DataAsync();
        (await seller.PostKeyedAsync($"{Orders}/in-store", body, key)).EnsureSuccessStatusCode();
        var tooMany = await seller.PostKeyedAsync($"{Orders}/in-store", body);

        Assert.Equal("Delivered", first.GetProperty("status").GetString());
        Assert.Equal("InStore", first.GetProperty("source").GetString());
        Assert.Equal(HttpStatusCode.Conflict, tooMany.StatusCode);
        Assert.Equal(1, await StockAsync(plant.VariantId));
        Assert.Equal(1, await MovementsAsync(plant.VariantId, StockReason.Sale));
    }

    [Fact]
    public async Task CatalogEditor_Gets403()
    {
        var editor = (await factory.SignInAsync(RoleConstants.CatalogEditor)).Client;

        Assert.Equal(HttpStatusCode.Forbidden, (await editor.GetAsync(Orders)).StatusCode);
    }
}
