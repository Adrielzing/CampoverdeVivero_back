using System.Net;
using Campoverde.Domain.Constants;
using Microsoft.EntityFrameworkCore;
using static Campoverde.Tests.Integration.CatalogApiClient;

namespace Campoverde.Tests.Integration;

[Collection(ApiCollection.Name)]
public class InventoryTests(ApiFactory factory)
{
    private async Task<(HttpClient Client, Guid VariantId, Guid UserId)> ArrangeAsync()
    {
        var session = await factory.SignInAsync(RoleConstants.CatalogEditor);
        return (session.Client, await session.Client.CreateVariantAsync(), session.UserId);
    }

    private Task<int> StockAsync(Guid id) =>
        factory.WithDbAsync(db => db.ProductVariants.Where(v => v.Id == id).Select(v => v.Stock).SingleAsync());

    private Task<int> MovementsAsync(Guid id) => factory.WithDbAsync(db => db.StockMovements.CountAsync(m => m.VariantId == id));

    [Fact]
    public async Task Intake_AddsStockAndRecordsWhoDidIt()
    {
        var (client, id, userId) = await ArrangeAsync();

        var level = await (await client.MoveStockAsync(id, 20)).DataAsync();

        Assert.Equal(20, level.GetProperty("stock").GetInt32());
        var history = await (await client.GetAsync($"{Admin}/variants/{id}/stock-movements")).DataAsync();
        var movement = Assert.Single(history.EnumerateArray());
        Assert.Equal("Intake", movement.GetProperty("reason").GetString());
        Assert.Equal("Persona de Prueba", movement.GetProperty("userName").GetString());
        Assert.Equal(userId, await factory.WithDbAsync(db => db.StockMovements.Where(m => m.VariantId == id).Select(m => m.UserId).SingleAsync()));
        Assert.Contains(factory.LogEvents, e => e.MessageTemplate.Text.StartsWith("Stock moved") && e.Properties["VariantId"].ToString().Contains(id.ToString()));
    }

    [Fact]
    public async Task Intake_SameKeyTwice_AddsOnce()
    {
        var (client, id, _) = await ArrangeAsync();
        var key = Guid.NewGuid().ToString();

        await client.MoveStockAsync(id, 20, key: key);
        var second = await client.MoveStockAsync(id, 20, key: key);

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(20, await StockAsync(id));
        Assert.Equal(1, await MovementsAsync(id));
    }

    [Fact]
    public async Task Adjustment_BelowZero_Returns409_AndChangesNothing()
    {
        var (client, id, _) = await ArrangeAsync();
        await client.MoveStockAsync(id, 2);

        var response = await client.MoveStockAsync(id, -3, "Adjustment");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("Stock.Insufficient", await response.Content.ReadAsStringAsync());
        Assert.Equal(2, await StockAsync(id));
        Assert.Equal(1, await MovementsAsync(id));
    }

    [Fact]
    public async Task TwoConcurrentRemovalsOfTheLastUnit_OnlyOneSucceeds()
    {
        var (client, id, _) = await ArrangeAsync();
        await client.MoveStockAsync(id, 1);

        var responses = await Task.WhenAll(client.MoveStockAsync(id, -1, "Adjustment"), client.MoveStockAsync(id, -1, "Adjustment"));

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], responses.Select(r => r.StatusCode).Order());
        Assert.Equal(0, await StockAsync(id));
        Assert.Equal(2, await MovementsAsync(id));
    }

    [Theory]
    [InlineData(1, "Sale", "x")]
    [InlineData(1, "Return", "x")]
    [InlineData(-1, "Intake", "x")]
    [InlineData(0, "Adjustment", "x")]
    [InlineData(-1, "Adjustment", null)]
    [InlineData(2000000, "Intake", "x")]
    public async Task InvalidMovements_Return400(int quantity, string reason, string? note)
    {
        var (client, id, _) = await ArrangeAsync();

        var response = await client.MoveStockAsync(id, quantity, reason, note);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, await MovementsAsync(id));
    }

    [Fact]
    public async Task UnknownVariant_Returns404()
    {
        var (client, _, _) = await ArrangeAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await client.MoveStockAsync(Guid.NewGuid(), 1)).StatusCode);
    }
}
