using Campoverde.Application.Common.Extensions;
using Campoverde.Application.Common.Interfaces;
using Campoverde.Domain.Constants;
using Campoverde.Domain.Entities;
using Campoverde.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using L = Campoverde.Domain.Enums.LightLevel;
using W = Campoverde.Domain.Enums.WateringLevel;

namespace Campoverde.Infrastructure.Persistence;

/// <summary>Datos de ejemplo para desarrollo. Precios y existencias inventados.</summary>
public static class CampoverdeDbSeeder
{
    private sealed record Size(string Label, int Pot, decimal Price, int Stock);

    private sealed record Plant(string Category, string Name, L Light, W Watering, string Description, Size[] Sizes, bool Active = true);

    private static readonly (string Email, string Name, string Role)[] Users =
    [
        ("admin@campoverde.test", "Ana Administradora", RoleConstants.Admin),
        ("catalogo@campoverde.test", "Carlos Catálogo", RoleConstants.CatalogEditor),
        ("ventas@campoverde.test", "Valeria Ventas", RoleConstants.Sales),
    ];

    private static readonly Plant[] Plants =
    [
        new("Interior", "Monstera deliciosa", L.Medium, W.Medium, "Hojas grandes y caladas, ideal para salas amplias.",
            [new("Pequeña", 14, 9.50m, 12), new("Mediana", 21, 18.50m, 6), new("Grande", 30, 38.00m, 2)]),
        new("Interior", "Potus", L.Low, W.Low, "Colgante y muy resistente.",
            [new("Pequeña", 12, 4.50m, 25), new("Mediana", 17, 8.00m, 10)]),
        new("Interior", "Sansevieria", L.Low, W.Low, "Aguanta poca luz y pocos riegos.",
            [new("Mediana", 15, 7.50m, 18), new("Grande", 24, 16.00m, 0)]),
        new("Interior", "Helecho de Boston", L.Medium, W.High, "Frondas densas, le gusta la humedad.",
            [new("Mediana", 18, 8.00m, 9)]),
        new("Exterior", "Lavanda", L.High, W.Low, "Aromática y de flor morada.",
            [new("Pequeña", 12, 4.75m, 40), new("Mediana", 18, 9.00m, 14)]),
        new("Exterior", "Buganvilla", L.High, W.Low, "Trepadora de floración abundante.",
            [new("Mediana", 20, 12.00m, 8), new("Grande", 35, 29.00m, 3)]),
        new("Exterior", "Hibisco", L.High, W.Medium, "Flores grandes durante casi todo el año.",
            [new("Mediana", 20, 11.00m, 0)]),
        new("Suculentas", "Echeveria", L.High, W.Low, "Roseta compacta.",
            [new("Pequeña", 7, 2.50m, 60), new("Mediana", 11, 4.50m, 0)]),
        new("Suculentas", "Aloe vera", L.High, W.Low, "De cuidado muy sencillo.",
            [new("Pequeña", 12, 3.50m, 30), new("Grande", 24, 14.00m, 5)]),
        new("Suculentas", "Cactus asiento de suegra", L.High, W.Low, "Cactus globoso de espinas amarillas.",
            [new("Pequeña", 10, 5.00m, 15), new("Grande", 28, 45.00m, 1)]),
        new("Aromáticas", "Romero", L.High, W.Low, "Para cocina y jardín.",
            [new("Pequeña", 12, 2.75m, 35)]),
        new("Aromáticas", "Albahaca", L.High, W.Medium, "Hoja fresca para cocinar.",
            [new("Pequeña", 12, 1.50m, 28)]),
        new("Aromáticas", "Menta", L.Medium, W.High, "Crece rápido; mejor en su propia maceta.",
            [new("Pequeña", 12, 1.75m, 20)], Active: false),
    ];

    public static async Task SeedAsync(
        CampoverdeDbContext db, IPasswordHasher hasher, string password, CancellationToken cancellationToken)
    {
        foreach (var (email, name, roleName) in Users)
        {
            if (await db.Users.AnyAsync(u => u.Email == email, cancellationToken))
            {
                continue;
            }

            var role = await db.Roles.SingleAsync(r => r.Name == roleName, cancellationToken);
            var user = new User { Email = email, FullName = name, PasswordHash = hasher.HashPassword(password) };
            user.UserRoles.Add(new UserRole { Role = role, RoleId = role.Id });
            db.Users.Add(user);
        }

        await db.SaveChangesAsync(cancellationToken);
        if (await db.Categories.AnyAsync(cancellationToken))
        {
            return;
        }

        var editorId = await db.Users.Where(u => u.Email == "catalogo@campoverde.test").Select(u => u.Id).SingleAsync(cancellationToken);
        var categories = Plants.Select(p => p.Category).Distinct()
            .ToDictionary(n => n, n => new Category { Name = n, Slug = n.ToSlug() });
        db.Categories.AddRange(categories.Values);

        foreach (var plant in Plants)
        {
            var product = new Product
            {
                Name = plant.Name,
                Slug = plant.Name.ToSlug(),
                Description = plant.Description,
                Category = categories[plant.Category],
                Light = plant.Light,
                Watering = plant.Watering,
                IsActive = plant.Active,
            };
            db.Products.Add(product);
            foreach (var size in plant.Sizes)
            {
                var variant = new ProductVariant
                {
                    Product = product, Label = size.Label, PotDiameterCm = size.Pot, Price = size.Price, Stock = size.Stock,
                };
                db.ProductVariants.Add(variant);
                if (size.Stock > 0)
                {
                    db.StockMovements.Add(new StockMovement
                    {
                        Variant = variant, Quantity = size.Stock, Reason = StockReason.Intake, UserId = editorId, Note = "Inventario inicial",
                    });
                }
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
