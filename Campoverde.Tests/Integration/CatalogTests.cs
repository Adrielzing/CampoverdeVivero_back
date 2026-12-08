using System.Net;
using System.Net.Http.Json;
using Campoverde.Domain.Constants;
using Microsoft.EntityFrameworkCore;
using static Campoverde.Tests.Integration.CatalogApiClient;

namespace Campoverde.Tests.Integration;

[Collection(ApiCollection.Name)]
public class CatalogTests(ApiFactory factory)
{
    private async Task<HttpClient> EditorAsync() => (await factory.SignInAsync(RoleConstants.CatalogEditor)).Client;

    [Fact]
    public async Task CreateProduct_SameName_GetsDistinctSlugWithoutAccents()
    {
        var editor = await EditorAsync();
        var suffix = Guid.NewGuid().ToString("N")[..8];

        var first = await editor.CreateProductAsync($"Árbol Niño {suffix}");
        var second = await editor.CreateProductAsync($"Árbol Niño {suffix}");

        Assert.Equal($"arbol-nino-{suffix}", first.GetProperty("slug").GetString());
        Assert.Equal($"arbol-nino-{suffix}-2", second.GetProperty("slug").GetString());
        Assert.False(first.GetProperty("isActive").GetBoolean());
    }

    [Fact]
    public async Task Product_WithoutActiveVariant_CannotBeActivated_AndDeactivatesWhenItLosesTheLast()
    {
        var editor = await EditorAsync();
        var id = (await editor.CreateProductAsync()).GetProperty("id").GetGuid();

        var refused = await editor.PutAsJsonAsync($"{Admin}/products/{id}/active", new { isActive = true });
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Contains("Product.NoActiveVariant", await refused.Content.ReadAsStringAsync());

        var variantId = await editor.CreateVariantAsync(id);
        Assert.Equal(HttpStatusCode.OK, (await editor.PutAsJsonAsync($"{Admin}/products/{id}/active", new { isActive = true })).StatusCode);

        await (await editor.PutAsJsonAsync($"{Admin}/variants/{variantId}",
            new { label = "Mediana", potDiameterCm = 14, price = 8.50m, isActive = false })).DataAsync();
        var product = await (await editor.GetAsync($"{Admin}/products/{id}")).DataAsync();
        Assert.False(product.GetProperty("isActive").GetBoolean());
    }

    [Theory]
    [InlineData("0")]
    [InlineData("0.001")]
    [InlineData("-3")]
    public async Task Variant_InvalidPrice_Returns400(string price)
    {
        var editor = await EditorAsync();
        var id = (await editor.CreateProductAsync()).GetProperty("id").GetGuid();

        var response = await editor.PostKeyedAsync($"{Admin}/products/{id}/variants",
            new { label = "Chica", price = decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task DuplicateVariantLabelAndCategoryName_Return409()
    {
        var editor = await EditorAsync();
        var id = (await editor.CreateProductAsync()).GetProperty("id").GetGuid();
        await editor.CreateVariantAsync(id, "Grande");
        var name = $"Aromaticas {Guid.NewGuid():N}";
        await editor.CreateCategoryAsync(name);

        var variant = await editor.PostKeyedAsync($"{Admin}/products/{id}/variants", new { label = "grande", price = 2m });
        var category = await editor.PostKeyedAsync($"{Admin}/categories", new { name = name.ToUpperInvariant() });

        Assert.Equal(HttpStatusCode.Conflict, variant.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, category.StatusCode);
    }

    [Fact]
    public async Task PriceChange_IsAuditedWithBeforeAndAfter()
    {
        var editor = await EditorAsync();
        var variantId = await editor.CreateVariantAsync();

        await (await editor.PutAsJsonAsync($"{Admin}/variants/{variantId}",
            new { label = "Mediana", potDiameterCm = 14, price = 9.75m, isActive = true })).DataAsync();

        var entry = Assert.Single(factory.Audit.Entries, e => e.EntityId == variantId && e.Action == "update");
        Assert.Contains("8.5", entry.Before);
        Assert.Contains("9.75", entry.After);
        var updatedBy = await factory.WithDbAsync(db => db.ProductVariants.Where(v => v.Id == variantId).Select(v => v.UpdatedBy).SingleAsync());
        Assert.NotNull(updatedBy);
    }

    [Fact]
    public async Task List_FiltersBySearchAndPages()
    {
        var editor = await EditorAsync();
        var token = Guid.NewGuid().ToString("N")[..8];
        for (var i = 0; i < 3; i++)
        {
            await editor.CreateProductAsync($"Helecho {token} {i}");
        }

        var page = await (await editor.GetAsync($"{Admin}/products?search={token.ToUpperInvariant()}&page=2&pageSize=2")).DataAsync();

        Assert.Equal(3, page.GetProperty("totalCount").GetInt32());
        Assert.Single(page.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task Sales_Role_Gets403()
    {
        var seller = (await factory.SignInAsync(RoleConstants.Sales)).Client;

        Assert.Equal(HttpStatusCode.Forbidden, (await seller.GetAsync($"{Admin}/products")).StatusCode);
    }
}
