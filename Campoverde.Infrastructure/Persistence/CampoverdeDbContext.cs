using Campoverde.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Campoverde.Infrastructure.Persistence;

public class CampoverdeDbContext(DbContextOptions<CampoverdeDbContext> options)
    : DbContext(options), IApplicationDbContext
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CampoverdeDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
