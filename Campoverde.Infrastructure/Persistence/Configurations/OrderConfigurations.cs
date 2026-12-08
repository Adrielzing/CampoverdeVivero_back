using Campoverde.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Campoverde.Infrastructure.Persistence.Configurations;

public sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("orders");
        builder.Property(o => o.Number).HasDefaultValueSql("nextval('order_numbers')");
        builder.Property(o => o.Source).HasConversion<string>().HasMaxLength(10);
        builder.Property(o => o.Status).HasConversion<string>().HasMaxLength(12);
        builder.Property(o => o.Delivery).HasConversion<string>().HasMaxLength(10);
        builder.Property(o => o.CustomerName).HasMaxLength(80);
        builder.Property(o => o.Phone).HasMaxLength(20);
        builder.Property(o => o.Sector).HasMaxLength(120);
        builder.Property(o => o.Subtotal).HasPrecision(12, 2);
        builder.Property(o => o.ShippingCost).HasPrecision(10, 2);
        builder.Property(o => o.TrackingKey).HasMaxLength(64);
        builder.Ignore(o => o.Code);
        builder.Ignore(o => o.Total);
        builder.HasIndex(o => o.Number).IsUnique();
        builder.HasIndex(o => o.TrackingKey).IsUnique();
        builder.HasIndex(o => new { o.Status, o.CreatedAt });
        builder.HasMany(o => o.Items).WithOne().HasForeignKey(i => i.OrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(o => o.History).WithOne().HasForeignKey(h => h.OrderId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> builder)
    {
        builder.ToTable("order_items", table => table.HasCheckConstraint("ck_order_items_quantity", "quantity > 0"));
        builder.Property(i => i.Id).ValueGeneratedNever();
        builder.Property(i => i.ProductName).HasMaxLength(120);
        builder.Property(i => i.VariantLabel).HasMaxLength(60);
        builder.Property(i => i.UnitPrice).HasPrecision(10, 2);
        builder.HasIndex(i => new { i.OrderId, i.VariantId }).IsUnique();
        builder.HasOne(i => i.Variant).WithMany().HasForeignKey(i => i.VariantId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class OrderStatusChangeConfiguration : IEntityTypeConfiguration<OrderStatusChange>
{
    public void Configure(EntityTypeBuilder<OrderStatusChange> builder)
    {
        builder.ToTable("order_status_history");
        builder.Property(h => h.Id).ValueGeneratedNever();
        builder.Property(h => h.Status).HasConversion<string>().HasMaxLength(12);
        builder.HasOne(h => h.User).WithMany().HasForeignKey(h => h.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class StoreSettingsConfiguration : IEntityTypeConfiguration<StoreSettings>
{
    public void Configure(EntityTypeBuilder<StoreSettings> builder)
    {
        builder.ToTable("store_settings");
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.WhatsAppNumber).HasColumnName("whatsapp_number").HasMaxLength(15);
        builder.Property(s => s.Address).HasMaxLength(200);
        builder.Property(s => s.OpeningHours).HasMaxLength(200);
    }
}
