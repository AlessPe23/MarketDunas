using MarketDunas.Api.Modules.Access;
using MarketDunas.Api.Modules.Catalog;
using Microsoft.EntityFrameworkCore;

namespace MarketDunas.Api.Infrastructure.Persistence;

public sealed class MarketDunasDbContext(DbContextOptions<MarketDunasDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();

    public DbSet<Product> Products => Set<Product>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<UnitOfMeasure> Units => Set<UnitOfMeasure>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MarketDunasDbContext).Assembly);
}
