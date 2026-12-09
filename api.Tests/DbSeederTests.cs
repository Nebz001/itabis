using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Itabis.Api.Data;
using Itabis.Api.Entities;

namespace Itabis.Api.Tests;

// Needs a reachable PostgreSQL and a test database connection (see DatabaseFixture).
[Collection("Database")]
public class DbSeederTests(DatabaseFixture database)
{
    [Fact]
    public async Task Seed_fills_an_empty_database_with_enough_data_to_test_paging_and_every_state()
    {
        await database.ResetAsync();
        using var scope = database.CreateScope();
        var provider = scope.ServiceProvider;

        await provider.GetRequiredService<DbSeeder>().SeedAsync();

        var db = provider.GetRequiredService<AppDbContext>();
        Assert.Equal(ApiTestHelpers.SeededCategoryCount, await db.AssetCategories.CountAsync());
        Assert.Equal(ApiTestHelpers.SeededUnitCount, await db.AssetUnits.CountAsync());
        Assert.True(ApiTestHelpers.SeededUnitCount > 20, "More than 20 units are needed to test paging.");

        // Every state and every condition appears at least once, and one category is inactive.
        var states = await db.AssetUnits.Select(u => u.State).Distinct().ToListAsync();
        Assert.Equal(Enum.GetValues<AssetState>().Order(), states.Order());
        var conditions = await db.AssetUnits.Select(u => u.Condition).Distinct().ToListAsync();
        Assert.Equal(Enum.GetValues<AssetCondition>().Order(), conditions.Order());
        Assert.Equal(1, await db.AssetCategories.CountAsync(c => !c.IsActive));

        // ERD v2: every unit has a name (at most 120 characters) and every category has a creation time.
        Assert.All(
            await db.AssetUnits.ToListAsync(),
            u =>
            {
                Assert.False(string.IsNullOrWhiteSpace(u.Name));
                Assert.True(u.Name.Length <= 120);
            });
        Assert.All(await db.AssetCategories.ToListAsync(), c => Assert.NotEqual(default, c.CreatedAt));
    }

    [Fact]
    public async Task Seed_can_run_again_without_adding_or_changing_anything()
    {
        await database.SeedAsync();
        using var scope = database.CreateScope();
        var provider = scope.ServiceProvider;

        await provider.GetRequiredService<DbSeeder>().SeedAsync();

        var db = provider.GetRequiredService<AppDbContext>();
        Assert.Equal(ApiTestHelpers.SeededCategoryCount, await db.AssetCategories.CountAsync());
        Assert.Equal(ApiTestHelpers.SeededUnitCount, await db.AssetUnits.CountAsync());
    }

    [Fact]
    public async Task Seed_adds_only_the_missing_demo_units_and_leaves_existing_rows_alone()
    {
        // A developer database that was seeded by the first version: some demo units exist, one was edited by hand.
        await database.SeedAsync();
        using var scope = database.CreateScope();
        var provider = scope.ServiceProvider;
        var db = provider.GetRequiredService<AppDbContext>();
        await db.AssetUnits.Where(u => u.AssetTag.StartsWith("ACC-000") && u.AssetTag != "ACC-0001").ExecuteDeleteAsync();
        await db.AssetUnits.Where(u => u.AssetTag == "LAP-0001").ExecuteUpdateAsync(s => s.SetProperty(u => u.Name, "Edited by hand"));
        var before = await db.AssetUnits.CountAsync();
        Assert.True(before < ApiTestHelpers.SeededUnitCount);

        await provider.GetRequiredService<DbSeeder>().SeedAsync();

        Assert.Equal(ApiTestHelpers.SeededUnitCount, await db.AssetUnits.CountAsync());
        Assert.Equal(ApiTestHelpers.SeededCategoryCount, await db.AssetCategories.CountAsync());
        Assert.Equal("Edited by hand", await db.AssetUnits.Where(u => u.AssetTag == "LAP-0001").Select(u => u.Name).SingleAsync());
    }
}
