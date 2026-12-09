using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Itabis.Api.Data;
using Itabis.Api.Entities;

namespace Itabis.Api.Tests;

// Needs a reachable PostgreSQL and a test database connection (see DatabaseFixture).
// The endpoints are anonymous for now (login comes in A11), so the "should be blocked" cases here are
// bad input (400), unknown ids (404), duplicates and old versions (409). 401 and 403 tests come with A11.
[Collection("Database")]
public class UnitsEndpointTests(DatabaseFixture database)
{
    private static readonly object Missing = new();

    private static readonly string[] UnitFields =
        ["assetTag", "category", "condition", "createdAt", "description", "id", "name", "state", "version"];

    private static Dictionary<string, object?> ValidUnit(Guid categoryId) => new()
    {
        ["assetTag"] = "NEW-0001",
        ["name"] = "Demo Tablet 01",
        ["categoryId"] = categoryId,
        ["description"] = "10-inch demo tablet",
        ["condition"] = "Good",
    };

    private static Dictionary<string, object?> WithField(Dictionary<string, object?> body, string field, object? value)
    {
        if (ReferenceEquals(value, Missing))
        {
            body.Remove(field);
        }
        else
        {
            body[field] = value;
        }

        return body;
    }

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, object body)
        => client.PostAsJsonAsync("/api/v1/units", body);

    private static Task<HttpResponseMessage> PutAsync(HttpClient client, string id, object body)
        => client.PutAsJsonAsync($"/api/v1/units/{id}", body);

    private static object UpdateBody(JsonElement unit, string name, uint? version = null) => new
    {
        name,
        categoryId = unit.GetProperty("category").GetProperty("id").GetGuid(),
        description = unit.GetProperty("description").GetString(),
        condition = unit.GetProperty("condition").GetString(),
        version = version ?? unit.GetProperty("version").GetUInt32(),
    };

    // ---- List ----

    [Fact]
    public async Task Get_units_returns_seeded_items_sorted_by_tag_with_the_public_fields_only()
    {
        await database.SeedAsync();

        var response = await database.CreateClient().GetAsync("/api/v1/units");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadJsonAsync();
        Assert.Equal(ApiTestHelpers.SeededUnitCount, page.GetProperty("totalCount").GetInt32());
        Assert.Equal(1, page.GetProperty("page").GetInt32());
        Assert.Equal(20, page.GetProperty("pageSize").GetInt32());
        var items = page.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(20, items.Count);

        var tags = items.Select(i => i.GetProperty("assetTag").GetString()!).ToList();
        Assert.Equal(tags.Order(StringComparer.Ordinal), tags);

        // Exactly these fields: the contract in A09, and no internal ones (categoryId, xmin).
        foreach (var item in items)
        {
            Assert.Equal(UnitFields, item.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
            Assert.Equal(["id", "name"], item.GetProperty("category").EnumerateObject().Select(p => p.Name).Order());
            Assert.True(item.GetProperty("version").GetUInt32() > 0);
        }

        var laptop = items.Single(i => i.GetProperty("assetTag").GetString() == "LAP-0004");
        Assert.Equal("Laptops", laptop.GetProperty("category").GetProperty("name").GetString());
        Assert.Equal("Damaged", laptop.GetProperty("condition").GetString());
        Assert.Equal("UnderRepair", laptop.GetProperty("state").GetString());
    }

    [Fact]
    public async Task Get_units_on_an_empty_database_returns_an_empty_list()
    {
        await database.ResetAsync();

        var page = await (await database.CreateClient().GetAsync("/api/v1/units")).ReadJsonAsync();

        Assert.Empty(page.GetProperty("items").EnumerateArray());
        Assert.Equal(0, page.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Get_units_pages_the_sorted_list()
    {
        await database.SeedAsync();
        var client = database.CreateClient();
        var all = (await (await client.GetAsync("/api/v1/units?pageSize=100")).ReadJsonAsync())
            .GetProperty("items").EnumerateArray().Select(i => i.GetProperty("assetTag").GetString()).ToList();

        var page = await (await client.GetAsync("/api/v1/units?page=3&pageSize=10")).ReadJsonAsync();

        Assert.Equal(3, page.GetProperty("page").GetInt32());
        Assert.Equal(10, page.GetProperty("pageSize").GetInt32());
        Assert.Equal(ApiTestHelpers.SeededUnitCount, page.GetProperty("totalCount").GetInt32());
        Assert.Equal(
            all.Skip(20).Take(10),
            page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("assetTag").GetString()));
    }

    [Theory]
    [InlineData("lap-000", 8)] // asset tag, ignoring case
    [InlineData("projector", 3)] // name
    [InlineData("cracked hinge", 1)] // description
    [InlineData("zzz-no-match", 0)]
    [InlineData("%", 0)] // wildcard characters are plain text, not patterns
    [InlineData("_", 0)]
    public async Task Get_units_search_matches_tag_name_or_description(string search, int expectedCount)
    {
        await database.SeedAsync();

        var page = await (await database.CreateClient()
            .GetAsync($"/api/v1/units?search={Uri.EscapeDataString(search)}")).ReadJsonAsync();

        Assert.Equal(expectedCount, page.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Get_units_filters_by_state_condition_and_category_and_combines_them()
    {
        await database.SeedAsync();
        var client = database.CreateClient();
        var laptops = await database.CategoryIdAsync("Laptops");
        using var scope = database.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var available = await (await client.GetAsync("/api/v1/units?state=Available&pageSize=100")).ReadJsonAsync();
        Assert.Equal(await db.AssetUnits.CountAsync(u => u.State == AssetState.Available), available.GetProperty("totalCount").GetInt32());
        Assert.All(available.GetProperty("items").EnumerateArray(), i => Assert.Equal("Available", i.GetProperty("state").GetString()));

        var damaged = await (await client.GetAsync("/api/v1/units?condition=Damaged&pageSize=100")).ReadJsonAsync();
        Assert.Equal(await db.AssetUnits.CountAsync(u => u.Condition == AssetCondition.Damaged), damaged.GetProperty("totalCount").GetInt32());

        var inLaptops = await (await client.GetAsync($"/api/v1/units?categoryId={laptops}&pageSize=100")).ReadJsonAsync();
        Assert.Equal(8, inLaptops.GetProperty("totalCount").GetInt32());

        var combined = await (await client.GetAsync($"/api/v1/units?categoryId={laptops}&state=Available&pageSize=100")).ReadJsonAsync();
        Assert.Equal(
            await db.AssetUnits.CountAsync(u => u.CategoryId == laptops && u.State == AssetState.Available),
            combined.GetProperty("totalCount").GetInt32());
    }

    // The "should be blocked" test for the list: the server validates, the browser is not trusted.
    [Theory]
    [InlineData("page=0")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    [InlineData("pageSize=abc")]
    [InlineData("state=Bogus")]
    [InlineData("condition=Bogus")]
    [InlineData("categoryId=not-a-guid")]
    public async Task Get_units_rejects_invalid_query_with_400(string query)
    {
        var response = await database.CreateClient().GetAsync($"/api/v1/units?{query}");

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
    }

    [Fact]
    public async Task Get_units_rejects_a_search_text_over_100_characters()
    {
        var response = await database.CreateClient().GetAsync($"/api/v1/units?search={new string('a', 101)}");

        await response.AssertFieldErrorAsync("search");
    }

    // ---- Get one ----

    [Fact]
    public async Task Get_unit_by_id_returns_the_unit()
    {
        await database.SeedAsync();
        var fromList = await database.FindUnitAsync("LAP-0001");

        var response = await database.CreateClient().GetAsync($"/api/v1/units/{fromList.GetProperty("id").GetGuid()}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var unit = await response.ReadJsonAsync();
        Assert.Equal(UnitFields, unit.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.Equal("LAP-0001", unit.GetProperty("assetTag").GetString());
        Assert.Equal("Laptops", unit.GetProperty("category").GetProperty("name").GetString());
    }

    [Fact]
    public async Task Get_unit_by_unknown_id_returns_404_with_a_code()
    {
        await database.SeedAsync();

        var response = await database.CreateClient().GetAsync($"/api/v1/units/{Guid.NewGuid()}");

        await response.AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
    }

    [Fact]
    public async Task Get_unit_by_an_id_that_is_not_a_guid_returns_404()
    {
        var response = await database.CreateClient().GetAsync("/api/v1/units/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---- Create ----

    [Fact]
    public async Task Post_unit_creates_it_as_Available_with_an_uppercase_tag()
    {
        await database.SeedAsync();
        var body = ValidUnit(await database.CategoryIdAsync("Laptops"));
        body["assetTag"] = "tab-0100";
        body["name"] = "  Demo Tablet 01  ";

        var response = await PostAsync(database.CreateClient(), body);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var unit = await response.ReadJsonAsync();
        var id = unit.GetProperty("id").GetGuid();
        Assert.EndsWith($"/api/v1/units/{id}", response.Headers.Location?.ToString());
        Assert.Equal("TAB-0100", unit.GetProperty("assetTag").GetString());
        Assert.Equal("Demo Tablet 01", unit.GetProperty("name").GetString());
        Assert.Equal("Available", unit.GetProperty("state").GetString());
        Assert.Equal("Laptops", unit.GetProperty("category").GetProperty("name").GetString());
        Assert.True(unit.GetProperty("version").GetUInt32() > 0);

        var again = await database.CreateClient().GetAsync($"/api/v1/units/{id}");
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
    }

    [Fact]
    public async Task Post_unit_stores_a_blank_description_as_null()
    {
        await database.SeedAsync();
        var body = ValidUnit(await database.CategoryIdAsync("Laptops"));
        body["description"] = "   ";

        var unit = await (await PostAsync(database.CreateClient(), body)).ReadJsonAsync();

        Assert.Equal(JsonValueKind.Null, unit.GetProperty("description").ValueKind);
    }

    [Fact]
    public async Task Post_unit_ignores_fields_the_server_controls()
    {
        await database.SeedAsync();
        var body = ValidUnit(await database.CategoryIdAsync("Laptops"));
        var forcedId = Guid.NewGuid();
        body["id"] = forcedId;
        body["state"] = "Archived";
        body["version"] = 7;
        body["createdAt"] = "2000-01-01T00:00:00Z";

        var response = await PostAsync(database.CreateClient(), body);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var unit = await response.ReadJsonAsync();
        Assert.NotEqual(forcedId, unit.GetProperty("id").GetGuid());
        Assert.Equal("Available", unit.GetProperty("state").GetString());
        Assert.True(unit.GetProperty("createdAt").GetDateTimeOffset().Year >= 2026);
    }

    public static TheoryData<string, object?> InvalidCreateFields => new()
    {
        { "assetTag", Missing },
        { "assetTag", null },
        { "assetTag", "" },
        { "assetTag", "AB" },
        { "assetTag", new string('A', 31) },
        { "assetTag", "LAP 01" },
        { "assetTag", "LAP_01" },
        { "assetTag", "LAP-01!" },
        { "name", Missing },
        { "name", "A" },
        { "name", "   " },
        { "name", " A " },
        { "name", new string('x', 121) },
        { "description", new string('x', 501) },
        { "condition", Missing },
        { "condition", "Bogus" },
        { "condition", 7 },
        { "categoryId", Missing },
        { "categoryId", null },
        { "categoryId", "00000000-0000-0000-0000-000000000000" },
    };

    [Theory]
    [MemberData(nameof(InvalidCreateFields))]
    public async Task Post_unit_rejects_invalid_input_with_400_and_names_the_field(string field, object? value)
    {
        await database.SeedAsync();
        var body = WithField(ValidUnit(await database.CategoryIdAsync("Laptops")), field, value);

        var response = await PostAsync(database.CreateClient(), body);

        await response.AssertFieldErrorAsync(field);
        using var scope = database.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(ApiTestHelpers.SeededUnitCount, await db.AssetUnits.CountAsync());
    }

    [Fact]
    public async Task Post_unit_does_not_show_internal_type_names_in_a_json_error()
    {
        await database.SeedAsync();
        var body = ValidUnit(await database.CategoryIdAsync("Laptops"));
        body["condition"] = "Bogus";

        var response = await PostAsync(database.CreateClient(), body);

        await response.AssertFieldErrorAsync("condition");
        var raw = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Itabis.Api", raw);
        Assert.DoesNotContain("System.", raw);
        Assert.DoesNotContain("LineNumber", raw);
    }

    [Fact]
    public async Task Post_unit_rejects_an_unknown_category()
    {
        await database.SeedAsync();
        var body = ValidUnit(Guid.NewGuid());

        await (await PostAsync(database.CreateClient(), body)).AssertFieldErrorAsync("categoryId");
    }

    [Fact]
    public async Task Post_unit_rejects_an_inactive_category()
    {
        await database.SeedAsync();
        var body = ValidUnit(await database.CategoryIdAsync("Legacy Equipment"));

        await (await PostAsync(database.CreateClient(), body)).AssertFieldErrorAsync("categoryId");
    }

    [Theory]
    [InlineData("LAP-0001")]
    [InlineData("lap-0001")]
    public async Task Post_unit_with_an_existing_tag_returns_409_even_when_the_case_differs(string tag)
    {
        await database.SeedAsync();
        var body = ValidUnit(await database.CategoryIdAsync("Laptops"));
        body["assetTag"] = tag;

        var response = await PostAsync(database.CreateClient(), body);

        await response.AssertProblemAsync(HttpStatusCode.Conflict, "DUPLICATE_ASSET_TAG");
        using var scope = database.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(ApiTestHelpers.SeededUnitCount, await db.AssetUnits.CountAsync());
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    public async Task Post_unit_with_an_empty_or_broken_body_returns_400(string content)
    {
        var response = await database.CreateClient().PostAsync(
            "/api/v1/units", new StringContent(content, System.Text.Encoding.UTF8, "application/json"));

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
    }

    // ---- Update ----

    [Fact]
    public async Task Put_unit_updates_the_fields_and_gives_a_new_version()
    {
        await database.SeedAsync();
        var before = await database.FindUnitAsync("LAP-0001");
        var id = before.GetProperty("id").GetString()!;
        var body = new
        {
            name = "Demo Laptop 01 (renamed)",
            categoryId = await database.CategoryIdAsync("Monitors"),
            description = "Moved to monitors for the test",
            condition = "Fair",
            version = before.GetProperty("version").GetUInt32(),
        };

        var response = await PutAsync(database.CreateClient(), id, body);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var after = await response.ReadJsonAsync();
        Assert.Equal("LAP-0001", after.GetProperty("assetTag").GetString());
        Assert.Equal("Demo Laptop 01 (renamed)", after.GetProperty("name").GetString());
        Assert.Equal("Monitors", after.GetProperty("category").GetProperty("name").GetString());
        Assert.Equal("Fair", after.GetProperty("condition").GetString());
        Assert.NotEqual(before.GetProperty("version").GetUInt32(), after.GetProperty("version").GetUInt32());

        var saved = await (await database.CreateClient().GetAsync($"/api/v1/units/{id}")).ReadJsonAsync();
        Assert.Equal("Demo Laptop 01 (renamed)", saved.GetProperty("name").GetString());
        Assert.Equal(after.GetProperty("version").GetUInt32(), saved.GetProperty("version").GetUInt32());
    }

    [Fact]
    public async Task Put_unit_never_changes_the_tag_or_the_state()
    {
        await database.SeedAsync();
        var before = await database.FindUnitAsync("LAP-0002"); // Assigned
        var body = new Dictionary<string, object?>
        {
            ["name"] = "Demo Laptop 02",
            ["categoryId"] = before.GetProperty("category").GetProperty("id").GetGuid(),
            ["description"] = before.GetProperty("description").GetString(),
            ["condition"] = "Good",
            ["version"] = before.GetProperty("version").GetUInt32(),
            ["assetTag"] = "ZZZ-9999",
            ["state"] = "Archived",
        };

        var after = await (await PutAsync(database.CreateClient(), before.GetProperty("id").GetString()!, body)).ReadJsonAsync();

        Assert.Equal("LAP-0002", after.GetProperty("assetTag").GetString());
        Assert.Equal("Assigned", after.GetProperty("state").GetString());
    }

    [Fact]
    public async Task Put_unit_with_an_old_version_returns_409_and_keeps_the_newer_data()
    {
        await database.SeedAsync();
        var original = await database.FindUnitAsync("LAP-0001");
        var id = original.GetProperty("id").GetString()!;
        var client = database.CreateClient();

        // Tab 1 saves first.
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(client, id, UpdateBody(original, "Saved by tab 1"))).StatusCode);

        // Tab 2 still holds the old version.
        var response = await PutAsync(client, id, UpdateBody(original, "Saved by tab 2"));

        await response.AssertProblemAsync(HttpStatusCode.Conflict, "VERSION_CONFLICT");
        var current = await (await client.GetAsync($"/api/v1/units/{id}")).ReadJsonAsync();
        Assert.Equal("Saved by tab 1", current.GetProperty("name").GetString());
    }

    [Fact]
    public async Task Put_unit_with_an_old_version_returns_409_even_when_nothing_would_change()
    {
        await database.SeedAsync();
        var original = await database.FindUnitAsync("LAP-0001");
        var id = original.GetProperty("id").GetString()!;
        var client = database.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(client, id, UpdateBody(original, "Same name"))).StatusCode);

        var response = await PutAsync(client, id, UpdateBody(original, "Same name"));

        await response.AssertProblemAsync(HttpStatusCode.Conflict, "VERSION_CONFLICT");
    }

    [Fact]
    public async Task Put_unit_with_an_unknown_id_returns_404()
    {
        await database.SeedAsync();
        var unit = await database.FindUnitAsync("LAP-0001");

        var response = await PutAsync(database.CreateClient(), Guid.NewGuid().ToString(), UpdateBody(unit, "Anything"));

        await response.AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
    }

    [Theory]
    [InlineData("name", "A")]
    [InlineData("name", "   ")]
    [InlineData("description", "too long")]
    [InlineData("condition", "Bogus")]
    [InlineData("version", null)]
    [InlineData("categoryId", null)]
    public async Task Put_unit_rejects_invalid_input_with_400_and_names_the_field(string field, object? value)
    {
        await database.SeedAsync();
        var unit = await database.FindUnitAsync("LAP-0001");
        var body = new Dictionary<string, object?>
        {
            ["name"] = "Demo Laptop 01",
            ["categoryId"] = unit.GetProperty("category").GetProperty("id").GetGuid(),
            ["description"] = "14-inch demo laptop",
            ["condition"] = "Good",
            ["version"] = unit.GetProperty("version").GetUInt32(),
        };
        body[field] = field == "description" ? new string('x', 501) : value;

        var response = await PutAsync(database.CreateClient(), unit.GetProperty("id").GetString()!, body);

        await response.AssertFieldErrorAsync(field);
    }

    [Fact]
    public async Task Put_unit_rejects_moving_a_unit_into_an_inactive_category()
    {
        await database.SeedAsync();
        var unit = await database.FindUnitAsync("LAP-0001");
        var body = new
        {
            name = "Demo Laptop 01",
            categoryId = await database.CategoryIdAsync("Legacy Equipment"),
            description = "14-inch demo laptop",
            condition = "Good",
            version = unit.GetProperty("version").GetUInt32(),
        };

        var response = await PutAsync(database.CreateClient(), unit.GetProperty("id").GetString()!, body);

        await response.AssertFieldErrorAsync("categoryId");
    }

    [Fact]
    public async Task Put_unit_may_keep_an_inactive_category_it_already_has()
    {
        await database.SeedAsync();
        var unit = await database.FindUnitAsync("LEG-0001"); // sits in the inactive "Legacy Equipment"

        var response = await PutAsync(database.CreateClient(), unit.GetProperty("id").GetString()!, UpdateBody(unit, "Old dock, renamed"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
