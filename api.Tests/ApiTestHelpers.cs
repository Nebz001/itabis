using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Itabis.Api.Data;

namespace Itabis.Api.Tests;

/// <summary>Small helpers shared by the endpoint tests. They read the real JSON, so they test what the browser sees.</summary>
internal static class ApiTestHelpers
{
    /// <summary>What DbSeeder adds to an empty database.</summary>
    public const int SeededUnitCount = 26;

    public const int SeededCategoryCount = 5;

    public static async Task SeedAsync(this DatabaseFixture database)
    {
        await database.ResetAsync();
        using var scope = database.CreateScope();
        await scope.ServiceProvider.GetRequiredService<DbSeeder>().SeedAsync();
    }

    public static async Task<JsonElement> ReadJsonAsync(this HttpResponseMessage response)
        => await response.Content.ReadFromJsonAsync<JsonElement>();

    /// <summary>Checks the A09 error format (status, code, traceId) and returns the body.</summary>
    public static async Task<JsonElement> AssertProblemAsync(
        this HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Contains("json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.ReadJsonAsync();
        Assert.Equal((int)status, problem.GetProperty("status").GetInt32());
        Assert.Equal(code, problem.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(problem.GetProperty("traceId").GetString()));
        return problem;
    }

    /// <summary>A 400 whose "errors" object names the given field (camelCase, as the browser form uses).</summary>
    public static async Task AssertFieldErrorAsync(this HttpResponseMessage response, string field)
    {
        var problem = await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        var errors = problem.GetProperty("errors");
        Assert.True(errors.TryGetProperty(field, out var messages), $"No error for \"{field}\". Body: {problem}");
        Assert.NotEmpty(messages.EnumerateArray());
    }

    public static async Task<Guid> CategoryIdAsync(this DatabaseFixture database, string name)
    {
        using var scope = database.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.AssetCategories.Where(c => c.Name == name).Select(c => c.Id).SingleAsync();
    }

    public static async Task<JsonElement> FindUnitAsync(this DatabaseFixture database, string assetTag)
    {
        var page = await (await database.CreateClient().GetAsync($"/api/v1/units?search={assetTag}")).ReadJsonAsync();
        return page.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("assetTag").GetString() == assetTag);
    }

    public static async Task<JsonElement> FindCategoryAsync(this DatabaseFixture database, string name)
    {
        var page = await (await database.CreateClient().GetAsync("/api/v1/categories?pageSize=100")).ReadJsonAsync();
        return page.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("name").GetString() == name);
    }
}
