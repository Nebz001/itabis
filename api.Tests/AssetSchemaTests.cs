using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SitesLend.Api.Data;

namespace SitesLend.Api.Tests;

// Proves that PostgreSQL itself enforces the rules from docs/erd.md (ERD v2), not only the C# code.
// The rows are inserted with SQL on purpose, so EF Core cannot stop a bad value first.
// All values go in as SQL parameters. Needs the test database (see DatabaseFixture), which is built by the migrations.
[Collection("Database")]
public class AssetSchemaTests(DatabaseFixture database)
{
    private const string NotNullViolation = "23502";
    private const string UniqueViolation = "23505";
    private const string CheckViolation = "23514";
    private const string ValueTooLong = "22001";

    [Fact]
    public async Task Unit_name_is_required_by_the_database()
    {
        await database.ResetAsync();
        using var scope = database.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var categoryId = await InsertCategoryAsync(db, "Laptops");

        await AssertSqlStateAsync(NotNullViolation, () => db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO "AssetUnits" ("Id", "AssetTag", "Name", "CategoryId", "Condition", "State", "CreatedAt")
            VALUES ({Guid.CreateVersion7()}, 'LAP-0001', NULL, {categoryId}, 'Good', 'Available', now())
            """));
    }

    [Fact]
    public async Task Unit_name_allows_120_characters_and_rejects_121()
    {
        await database.ResetAsync();
        using var scope = database.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var categoryId = await InsertCategoryAsync(db, "Laptops");

        await InsertUnitAsync(db, categoryId, "LAP-0001", name: new string('N', 120));

        await AssertSqlStateAsync(
            ValueTooLong,
            () => InsertUnitAsync(db, categoryId, "LAP-0002", name: new string('N', 121)));
    }

    [Fact]
    public async Task Category_created_at_is_required_by_the_database()
    {
        await database.ResetAsync();
        using var scope = database.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await AssertSqlStateAsync(NotNullViolation, () => db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO "AssetCategories" ("Id", "Name", "IsActive", "CreatedAt")
            VALUES ({Guid.CreateVersion7()}, 'Laptops', true, NULL)
            """));
    }

    [Fact]
    public async Task Unit_condition_must_be_a_known_value()
    {
        await database.ResetAsync();
        using var scope = database.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var categoryId = await InsertCategoryAsync(db, "Laptops");

        await AssertSqlStateAsync(
            CheckViolation,
            () => InsertUnitAsync(db, categoryId, "LAP-0001", condition: "Broken"));
    }

    [Fact]
    public async Task Unit_state_must_be_a_known_value()
    {
        await database.ResetAsync();
        using var scope = database.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var categoryId = await InsertCategoryAsync(db, "Laptops");

        await AssertSqlStateAsync(
            CheckViolation,
            () => InsertUnitAsync(db, categoryId, "LAP-0001", state: "Lost"));
    }

    [Fact]
    public async Task Asset_tag_is_unique_ignoring_case()
    {
        await database.ResetAsync();
        using var scope = database.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var categoryId = await InsertCategoryAsync(db, "Laptops");
        await InsertUnitAsync(db, categoryId, "LAP-0001");

        await AssertSqlStateAsync(UniqueViolation, () => InsertUnitAsync(db, categoryId, "lap-0001"));
    }

    [Fact]
    public async Task Active_category_names_are_unique_ignoring_case()
    {
        await database.ResetAsync();
        using var scope = database.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await InsertCategoryAsync(db, "Laptops");

        await AssertSqlStateAsync(UniqueViolation, () => InsertCategoryAsync(db, "laptops"));
    }

    [Fact]
    public async Task An_inactive_category_does_not_block_its_name()
    {
        await database.ResetAsync();
        using var scope = database.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await InsertCategoryAsync(db, "Laptops", isActive: false);

        // The same name (even in other letters) is free again, because the old one is inactive.
        await InsertCategoryAsync(db, "LAPTOPS");

        Assert.Equal(2, await db.AssetCategories.CountAsync());
    }

    private static async Task<Guid> InsertCategoryAsync(AppDbContext db, string name, bool isActive = true)
    {
        var id = Guid.CreateVersion7();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO "AssetCategories" ("Id", "Name", "IsActive", "CreatedAt")
            VALUES ({id}, {name}, {isActive}, now())
            """);
        return id;
    }

    private static Task<int> InsertUnitAsync(
        AppDbContext db,
        Guid categoryId,
        string tag,
        string name = "Test unit",
        string condition = "Good",
        string state = "Available")
        => db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO "AssetUnits" ("Id", "AssetTag", "Name", "CategoryId", "Condition", "State", "CreatedAt")
            VALUES ({Guid.CreateVersion7()}, {tag}, {name}, {categoryId}, {condition}, {state}, now())
            """);

    // The provider error may arrive directly or wrapped, so look at both.
    private static async Task AssertSqlStateAsync(string expectedSqlState, Func<Task> action)
    {
        var exception = await Assert.ThrowsAnyAsync<Exception>(action);
        var postgres = exception as PostgresException ?? exception.InnerException as PostgresException;

        Assert.NotNull(postgres);
        Assert.Equal(expectedSqlState, postgres.SqlState);
    }
}
