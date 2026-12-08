using Campoverde.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Campoverde.Tests.Integration;

[Collection(ApiCollection.Name)]
public class SchemaTests(ApiFactory factory)
{
    [Fact]
    public async Task Migration_SeedsTheFourRoles()
    {
        var names = await factory.WithDbAsync(db => db.Roles.Select(r => r.Name).OrderBy(n => n).ToListAsync());

        Assert.Equal(["Admin", "CatalogEditor", "Customer", "Sales"], names);
    }

    [Theory]
    [InlineData(-1, 5)]
    [InlineData(1, 0)]
    public async Task Database_RejectsNegativeStockAndZeroPrice(int stock, int price)
    {
        await Assert.ThrowsAsync<DbUpdateException>(() => factory.WithDbAsync(db =>
        {
            var category = new Category { Name = "Schema", Slug = $"schema-{Guid.NewGuid():N}" };
            var product = new Product { Name = "Schema", Slug = $"schema-{Guid.NewGuid():N}", Category = category };
            product.Variants.Add(new ProductVariant { Label = "Única", Price = price, Stock = stock });
            db.Products.Add(product);
            return db.SaveChangesAsync();
        }));
    }
}
