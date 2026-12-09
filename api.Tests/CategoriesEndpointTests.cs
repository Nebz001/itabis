using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Itabis.Api.Data;

namespace Itabis.Api.Tests;

// Needs a reachable PostgreSQL and a test database connection (see DatabaseFixture).
// The endpoints are anonymous for now (login comes in A11), so the "should be blocked" cases here are
// bad input (400), unknown ids (404) and duplicate names (409). 401 and 403 tests come with A11.
[Collection("Database")]
public class CategoriesEndpointTests(DatabaseFixture database)
{
    private static readonly object Missing = new();

    private static readonly string[] CategoryFields = ["createdAt", "description", "id", "isActive", "name"];

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, object body)
        => client.PostAsJsonAsync("/api/v1/categories", body);

    private static Task<HttpResponseMessage> PutAsync(HttpClient client, Guid id, object body)
        => client.PutAsJsonAsync($"/api/v1/categories/{id}", body);

    private static async Task<int> CountAsync(DatabaseFixture database)
    {
        using var scope = database.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().AssetCategories.CountAsync();
    }

    // ---- List ----

    [Fact]
    public async Task Get_categories_returns_seeded_items_sorted_by_name_with_the_public_fields_only()
    {
        await database.SeedAsync();

        var response = await database.CreateClient().GetAsync("/api/v1/categories");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadJsonAsync();
        Assert.Equal(ApiTestHelpers.SeededCategoryCount, page.GetProperty("totalCount").GetInt32());
        Assert.Equal(1, page.GetProperty("page").GetInt32());
        Assert.Equal(20, page.GetProperty("pageSize").GetInt32());
        var items = page.GetProperty("items").EnumerateArray().ToList();
        var names = items.Select(i => i.GetProperty("name").GetString()!).ToList();
        Assert.Equal(names.Order(StringComparer.OrdinalIgnoreCase), names);
        Assert.All(items, i => Assert.Equal(CategoryFields, i.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal)));
    }

    [Fact]
    public async Task Get_categories_on_an_empty_database_returns_an_empty_list()
    {
        await database.ResetAsync();

        var page = await (await database.CreateClient().GetAsync("/api/v1/categories")).ReadJsonAsync();

        Assert.Empty(page.GetProperty("items").EnumerateArray());
        Assert.Equal(0, page.GetProperty("totalCount").GetInt32());
    }

    [Theory]
    [InlineData("lap", 1)] // name, ignoring case
    [InlineData("projectors", 1)] // description
    [InlineData("zzz-no-match", 0)]
    [InlineData("%", 0)] // wildcard characters are plain text, not patterns
    public async Task Get_categories_search_matches_name_or_description(string search, int expectedCount)
    {
        await database.SeedAsync();

        var page = await (await database.CreateClient()
            .GetAsync($"/api/v1/categories?search={Uri.EscapeDataString(search)}")).ReadJsonAsync();

        Assert.Equal(expectedCount, page.GetProperty("totalCount").GetInt32());
    }

    [Theory]
    [InlineData("true", 4)]
    [InlineData("false", 1)]
    public async Task Get_categories_filters_by_isActive(string isActive, int expectedCount)
    {
        await database.SeedAsync();

        var page = await (await database.CreateClient().GetAsync($"/api/v1/categories?isActive={isActive}")).ReadJsonAsync();

        Assert.Equal(expectedCount, page.GetProperty("totalCount").GetInt32());
        Assert.All(
            page.GetProperty("items").EnumerateArray(),
            i => Assert.Equal(bool.Parse(isActive), i.GetProperty("isActive").GetBoolean()));
    }

    [Fact]
    public async Task Get_categories_pages_the_sorted_list()
    {
        await database.SeedAsync();
        var client = database.CreateClient();
        var all = (await (await client.GetAsync("/api/v1/categories?pageSize=100")).ReadJsonAsync())
            .GetProperty("items").EnumerateArray().Select(i => i.GetProperty("name").GetString()).ToList();

        var page = await (await client.GetAsync("/api/v1/categories?page=3&pageSize=2")).ReadJsonAsync();

        Assert.Equal(ApiTestHelpers.SeededCategoryCount, page.GetProperty("totalCount").GetInt32());
        Assert.Equal(all.Skip(4).Take(2), page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("name").GetString()));
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    [InlineData("isActive=maybe")]
    public async Task Get_categories_rejects_invalid_query_with_400(string query)
    {
        var response = await database.CreateClient().GetAsync($"/api/v1/categories?{query}");

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
    }

    // ---- Create ----

    [Fact]
    public async Task Post_category_creates_an_active_category()
    {
        await database.SeedAsync();

        var response = await PostAsync(database.CreateClient(), new { name = "  Tablets  ", description = "Touch screen tablets" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var category = await response.ReadJsonAsync();
        var id = category.GetProperty("id").GetGuid();
        Assert.EndsWith($"/api/v1/categories/{id}", response.Headers.Location?.ToString());
        Assert.Equal("Tablets", category.GetProperty("name").GetString());
        Assert.True(category.GetProperty("isActive").GetBoolean());
        Assert.Equal(ApiTestHelpers.SeededCategoryCount + 1, await CountAsync(database));
    }

    [Fact]
    public async Task Post_category_ignores_fields_the_server_controls()
    {
        await database.SeedAsync();
        var forcedId = Guid.NewGuid();

        var response = await PostAsync(database.CreateClient(), new { id = forcedId, name = "Tablets", isActive = false });

        var category = await response.ReadJsonAsync();
        Assert.NotEqual(forcedId, category.GetProperty("id").GetGuid());
        Assert.True(category.GetProperty("isActive").GetBoolean());
    }

    public static TheoryData<string, object?> InvalidCreateFields => new()
    {
        { "name", Missing },
        { "name", null },
        { "name", "A" },
        { "name", "   " },
        { "name", " A " },
        { "name", new string('x', 101) },
        { "description", new string('x', 501) },
    };

    [Theory]
    [MemberData(nameof(InvalidCreateFields))]
    public async Task Post_category_rejects_invalid_input_with_400_and_names_the_field(string field, object? value)
    {
        await database.SeedAsync();
        var body = new Dictionary<string, object?> { ["name"] = "Tablets", ["description"] = "Touch screen tablets" };
        if (ReferenceEquals(value, Missing))
        {
            body.Remove(field);
        }
        else
        {
            body[field] = value;
        }

        var response = await PostAsync(database.CreateClient(), body);

        await response.AssertFieldErrorAsync(field);
        Assert.Equal(ApiTestHelpers.SeededCategoryCount, await CountAsync(database));
    }

    [Theory]
    [InlineData("Laptops")]
    [InlineData("laptops")]
    [InlineData("  LAPTOPS  ")]
    public async Task Post_category_with_an_existing_active_name_returns_409_even_when_the_case_differs(string name)
    {
        await database.SeedAsync();

        var response = await PostAsync(database.CreateClient(), new { name });

        await response.AssertProblemAsync(HttpStatusCode.Conflict, "DUPLICATE_CATEGORY_NAME");
        Assert.Equal(ApiTestHelpers.SeededCategoryCount, await CountAsync(database));
    }

    [Fact]
    public async Task Post_category_may_reuse_the_name_of_an_inactive_category()
    {
        await database.SeedAsync();

        var response = await PostAsync(database.CreateClient(), new { name = "legacy equipment" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    // ---- Update ----

    [Fact]
    public async Task Put_category_updates_name_description_and_isActive()
    {
        await database.SeedAsync();
        var id = await database.CategoryIdAsync("Accessories");

        var response = await PutAsync(database.CreateClient(), id, new { name = "Peripherals", description = (string?)null, isActive = false });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var category = await response.ReadJsonAsync();
        Assert.Equal("Peripherals", category.GetProperty("name").GetString());
        Assert.Equal(JsonValueKind.Null, category.GetProperty("description").ValueKind);
        Assert.False(category.GetProperty("isActive").GetBoolean());

        var active = await (await database.CreateClient().GetAsync("/api/v1/categories?isActive=true")).ReadJsonAsync();
        Assert.Equal(3, active.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Put_category_may_change_only_the_case_of_its_own_name()
    {
        await database.SeedAsync();
        var id = await database.CategoryIdAsync("Laptops");

        var response = await PutAsync(database.CreateClient(), id, new { name = "LAPTOPS", isActive = true });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Put_category_with_another_active_categorys_name_returns_409()
    {
        await database.SeedAsync();
        var id = await database.CategoryIdAsync("Monitors");

        var response = await PutAsync(database.CreateClient(), id, new { name = "laptops", isActive = true });

        await response.AssertProblemAsync(HttpStatusCode.Conflict, "DUPLICATE_CATEGORY_NAME");
        var unchanged = await database.FindCategoryAsync("Monitors");
        Assert.Equal("Monitors", unchanged.GetProperty("name").GetString());
    }

    [Fact]
    public async Task Put_category_cannot_reactivate_a_name_that_an_active_category_now_uses()
    {
        await database.SeedAsync();
        var legacyId = await database.CategoryIdAsync("Legacy Equipment");
        Assert.Equal(HttpStatusCode.Created, (await PostAsync(database.CreateClient(), new { name = "Legacy Equipment" })).StatusCode);

        var response = await PutAsync(database.CreateClient(), legacyId, new { name = "Legacy Equipment", isActive = true });

        await response.AssertProblemAsync(HttpStatusCode.Conflict, "DUPLICATE_CATEGORY_NAME");
    }

    [Fact]
    public async Task Put_category_with_an_unknown_id_returns_404()
    {
        await database.SeedAsync();

        var response = await PutAsync(database.CreateClient(), Guid.NewGuid(), new { name = "Anything", isActive = true });

        await response.AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
    }

    [Theory]
    [InlineData("name", "A")]
    [InlineData("name", "   ")]
    [InlineData("name", null)]
    [InlineData("isActive", null)]
    public async Task Put_category_rejects_invalid_input_with_400_and_names_the_field(string field, object? value)
    {
        await database.SeedAsync();
        var id = await database.CategoryIdAsync("Laptops");
        var body = new Dictionary<string, object?> { ["name"] = "Laptops", ["description"] = "x", ["isActive"] = true };
        body[field] = value;

        var response = await PutAsync(database.CreateClient(), id, body);

        await response.AssertFieldErrorAsync(field);
    }
}
