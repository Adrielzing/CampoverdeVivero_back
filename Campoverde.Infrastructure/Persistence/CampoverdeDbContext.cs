using Campoverde.Application.Common.Interfaces;
using Campoverde.Domain.Common;
using Campoverde.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Campoverde.Infrastructure.Persistence;

public class CampoverdeDbContext(DbContextOptions<CampoverdeDbContext> options, ICurrentUserService? currentUser = null)
    : DbContext(options), IApplicationDbContext
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductVariant> ProductVariants => Set<ProductVariant>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderStatusChange> OrderStatusChanges => Set<OrderStatusChange>();
    public DbSet<StoreSettings> StoreSettings => Set<StoreSettings>();

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        // Quién y cuándo creó o cambió cada registro.
        foreach (var entry in ChangeTracker.Entries<IAuditableEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedBy ??= currentUser?.UserId;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = DateTimeOffset.UtcNow;
                entry.Entity.UpdatedBy = currentUser?.UserId;
            }
        }

        return base.SaveChangesAsync(cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasSequence<long>("order_numbers").StartsAt(1001);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CampoverdeDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
