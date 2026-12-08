using Campoverde.Application.Common.Interfaces;
using Campoverde.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Campoverde.Tests.Integration;

/// <summary>Usa su propia base: el sembrador necesita partir de cero.</summary>
[Collection(ApiCollection.Name)]
public class SeederTests(ApiFactory factory) : IAsyncLifetime
{
    private CampoverdeDbContext _db = null!;

    public async Task InitializeAsync()
    {
        var builder = new Npgsql.NpgsqlConnectionStringBuilder(factory.AdminConnectionString) { Database = $"seed_{Guid.NewGuid():N}" };
        _db = new CampoverdeDbContext(new DbContextOptionsBuilder<CampoverdeDbContext>()
            .UseNpgsql(builder.ConnectionString).UseSnakeCaseNamingConvention().Options);
        await _db.Database.MigrateAsync();
        await SeedAsync();
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private async Task SeedAsync()
    {
        using var scope = factory.Services.CreateScope();
        await CampoverdeDbSeeder.SeedAsync(
            _db, scope.ServiceProvider.GetRequiredService<IPasswordHasher>(), "Clave-de-ejemplo-1", CancellationToken.None);
    }

    [Fact]
    public async Task Seed_CreatesTheSampleCatalogAndOneUserPerRole()
    {
        Assert.Equal(4, await _db.Categories.CountAsync());
        Assert.Equal(13, await _db.Products.CountAsync());
        var users = await _db.Users.Select(u => new { u.Email, Role = u.UserRoles.Single().Role.Name }).OrderBy(u => u.Email).ToListAsync();
        Assert.Equal(
            ["admin@campoverde.test:Admin", "catalogo@campoverde.test:CatalogEditor", "ventas@campoverde.test:Sales"],
            users.Select(u => $"{u.Email}:{u.Role}"));
        Assert.All(await _db.ProductVariants.ToListAsync(), v => Assert.InRange(v.Price, 1.50m, 45.00m));
        Assert.All(await _db.Products.Include(p => p.Variants).ToListAsync(), p => Assert.InRange(p.Variants.Count, 1, 3));
    }

    [Fact]
    public async Task Seed_RunTwice_DoesNotDuplicate()
    {
        await SeedAsync();

        Assert.Equal(13, await _db.Products.CountAsync());
        Assert.Equal(3, await _db.Users.CountAsync());
    }

    [Fact]
    public async Task Seed_HasSoldOutSize_SoldOutProduct_AndInactiveProduct()
    {
        var products = await _db.Products.Include(p => p.Variants).ToListAsync();

        Assert.Contains(products, p => p.Variants.Any(v => v.Stock == 0) && p.Variants.Any(v => v.Stock > 0));
        Assert.Contains(products, p => p.IsActive && p.Variants.All(v => v.Stock == 0));
        Assert.Contains(products, p => !p.IsActive);
    }

    [Fact]
    public async Task Seed_StockEqualsTheSumOfMovements()
    {
        var sums = await _db.StockMovements.GroupBy(m => m.VariantId)
            .Select(g => new { g.Key, Total = g.Sum(m => m.Quantity) }).ToDictionaryAsync(g => g.Key, g => g.Total);

        Assert.All(await _db.ProductVariants.ToListAsync(), v => Assert.Equal(v.Stock, sums.GetValueOrDefault(v.Id)));
    }

    [Fact]
    public async Task Seed_HasStoreData_AndOneOrderPerStatus()
    {
        Assert.NotEmpty((await _db.StoreSettings.SingleAsync()).WhatsAppNumber);
        var statuses = await _db.Orders.Select(o => o.Status).ToListAsync();
        Assert.Equal(Enum.GetValues<Campoverde.Domain.Enums.OrderStatus>(), statuses.Order());
        Assert.All(await _db.Orders.Include(o => o.Items).Include(o => o.History).ToListAsync(), o =>
        {
            Assert.Equal(o.Items.Sum(i => i.UnitPrice * i.Quantity), o.Subtotal);
            Assert.Contains(o.History, h => h.Status == o.Status);
        });
    }
}
