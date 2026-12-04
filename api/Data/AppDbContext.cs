using Microsoft.EntityFrameworkCore;
using Itabis.Api.Entities;

namespace Itabis.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<AssetCategory> AssetCategories => Set<AssetCategory>();

    public DbSet<AssetUnit> AssetUnits => Set<AssetUnit>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
}
