using Campoverde.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Campoverde.Infrastructure.Persistence.Configurations;

public sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.ToTable("categories");
        builder.Property(c => c.Name).HasMaxLength(60);
        builder.Property(c => c.Slug).HasMaxLength(80);
        builder.HasIndex(c => c.Slug).IsUnique();
    }
}

public sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("products");
        builder.Property(p => p.Name).HasMaxLength(120);
        builder.Property(p => p.Slug).HasMaxLength(140);
        builder.Property(p => p.Description).HasMaxLength(2000);
        builder.Property(p => p.Light).HasConversion<string>().HasMaxLength(10);
        builder.Property(p => p.Watering).HasConversion<string>().HasMaxLength(10);
        builder.HasIndex(p => p.Slug).IsUnique();
        builder.HasOne(p => p.Category).WithMany(c => c.Products)
            .HasForeignKey(p => p.CategoryId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ProductVariantConfiguration : IEntityTypeConfiguration<ProductVariant>
{
    public void Configure(EntityTypeBuilder<ProductVariant> builder)
    {
        builder.ToTable("product_variants", table =>
        {
            table.HasCheckConstraint("ck_product_variants_stock", "stock >= 0");
            table.HasCheckConstraint("ck_product_variants_price", "price > 0");
        });
        builder.Property(v => v.Label).HasMaxLength(60);
        builder.Property(v => v.Price).HasPrecision(10, 2);
        builder.HasIndex(v => new { v.ProductId, v.Label }).IsUnique();
        builder.HasOne(v => v.Product).WithMany(p => p.Variants)
            .HasForeignKey(v => v.ProductId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ProductImageConfiguration : IEntityTypeConfiguration<ProductImage>
{
    public void Configure(EntityTypeBuilder<ProductImage> builder)
    {
        builder.ToTable("product_images");
        builder.Property(i => i.Path).HasMaxLength(255);
        builder.Property(i => i.Alt).HasMaxLength(160);
        builder.HasOne(i => i.Product).WithMany(p => p.Images)
            .HasForeignKey(i => i.ProductId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class StockMovementConfiguration : IEntityTypeConfiguration<StockMovement>
{
    public void Configure(EntityTypeBuilder<StockMovement> builder)
    {
        builder.ToTable("stock_movements");
        builder.Property(m => m.Reason).HasConversion<string>().HasMaxLength(12);
        builder.Property(m => m.Note).HasMaxLength(200);
        builder.HasIndex(m => new { m.VariantId, m.CreatedAt });
        // Un pedido solo puede descontar (o devolver) una vez cada tamaño.
        builder.HasIndex(m => new { m.OrderId, m.VariantId, m.Reason }).IsUnique().HasFilter("order_id IS NOT NULL");
        builder.HasOne(m => m.Variant).WithMany().HasForeignKey(m => m.VariantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(m => m.User).WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}
