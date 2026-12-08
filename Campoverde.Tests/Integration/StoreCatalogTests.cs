using System.Net;
using System.Net.Http.Json;
using Campoverde.Domain.Constants;
using static Campoverde.Tests.Integration.CatalogApiClient;
using static Campoverde.Tests.Integration.StoreApiClient;

namespace Campoverde.Tests.Integration;

[Collection(ApiCollection.Name)]
public class StoreCatalogTests(ApiFactory factory)
{
    private async Task<int> CountAsync(string search) =>
        (await factory.PublicAsync($"products?search={Uri.EscapeDataString(search)}")).GetProperty("totalCount").GetInt32();

    [Fact]
    public async Task Anonymous_SeesAPublishedPlant_WithoutInternalFields()
    {
        var plant = await factory.PublishAsync(stock: 4);

        var detail = await factory.PublicAsync($"products/{plant.Slug}");
        var raw = detail.GetRawText();

        Assert.Equal(plant.Name, detail.GetProperty("name").GetString());
        var variant = Assert.Single(detail.GetProperty("variants").EnumerateArray());
        Assert.Equal(8.50m, variant.GetProperty("price").GetDecimal());
        Assert.Equal(4, variant.GetProperty("stock").GetInt32());
        Assert.DoesNotContain("isActive", raw);
        Assert.DoesNotContain("createdBy", raw);
        Assert.Equal(1, await CountAsync(plant.Name));
    }

    [Fact]
    public async Task HiddenPlant_AndInactiveCategory_AreNotShown()
    {
        var admin = (await factory.SignInAsync(RoleConstants.Admin)).Client;
        var hidden = await factory.PublishAsync();
        var inCategory = await factory.PublishAsync();
        (await admin.PutAsJsonAsync($"{Admin}/products/{hidden.ProductId}/active", new { isActive = false })).EnsureSuccessStatusCode();
        (await admin.PutAsJsonAsync($"{Admin}/categories/{inCategory.CategoryId}",
            new { name = $"Oculta {Guid.NewGuid():N}", isActive = false })).EnsureSuccessStatusCode();

        foreach (var plant in new[] { hidden, inCategory })
        {
            Assert.Equal(0, await CountAsync(plant.Name));
            Assert.Equal(HttpStatusCode.NotFound, (await factory.SecureClient().GetAsync($"{Store}/products/{plant.Slug}")).StatusCode);
        }

        var categories = (await factory.PublicAsync("categories")).GetRawText();
        Assert.DoesNotContain("Oculta", categories);
    }

    [Fact]
    public async Task List_FiltersByCategorySlug_AndShowsSoldOutAsNotInStock()
    {
        var soldOut = await factory.PublishAsync(stock: 0);
        var categories = await factory.PublicAsync("categories");
        var list = await factory.PublicAsync($"products?search={Uri.EscapeDataString(soldOut.Name)}");
        var item = Assert.Single(list.GetProperty("items").EnumerateArray());
        Assert.False(item.GetProperty("inStock").GetBoolean());

        var slug = categories.EnumerateArray().First().GetProperty("slug").GetString();
        var filtered = await factory.PublicAsync($"products?category={slug}&pageSize=100");
        Assert.All(filtered.GetProperty("items").EnumerateArray(),
            p => Assert.Equal(categories.EnumerateArray().First().GetProperty("name").GetString(), p.GetProperty("categoryName").GetString()));
    }
}
