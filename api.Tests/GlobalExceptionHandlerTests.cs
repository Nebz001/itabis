using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Itabis.Api.Middleware;

namespace Itabis.Api.Tests;

// No database needed: the handler is called directly.
public class GlobalExceptionHandlerTests
{
    private static async Task<(HttpContext Context, string Raw)> HandleAsync(Exception exception)
    {
        var context = new DefaultHttpContext { RequestServices = new ServiceCollection().BuildServiceProvider() };
        context.Response.Body = new MemoryStream();

        var handled = await new GlobalExceptionHandler(NullLogger<GlobalExceptionHandler>.Instance)
            .TryHandleAsync(context, exception, CancellationToken.None);

        Assert.True(handled);
        context.Response.Body.Position = 0;
        return (context, await new StreamReader(context.Response.Body).ReadToEndAsync());
    }

    [Fact]
    public async Task An_unexpected_exception_returns_500_with_a_trace_id_and_no_technical_details()
    {
        var (context, raw) = await HandleAsync(
            new InvalidOperationException("SELECT * FROM \"AspNetUsers\" WHERE password = 'hunter2' failed"));

        Assert.Equal(500, context.Response.StatusCode);
        Assert.StartsWith("application/problem+json", context.Response.ContentType);
        using var body = JsonDocument.Parse(raw);
        Assert.Equal(500, body.RootElement.GetProperty("status").GetInt32());
        Assert.Equal("INTERNAL_ERROR", body.RootElement.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(body.RootElement.GetProperty("traceId").GetString()));
        Assert.DoesNotContain("SELECT", raw);
        Assert.DoesNotContain("hunter2", raw);
        Assert.DoesNotContain("InvalidOperationException", raw);
        Assert.DoesNotContain("   at ", raw); // no stack trace
    }

    [Fact]
    public async Task An_api_exception_keeps_its_status_code_and_message()
    {
        var (context, raw) = await HandleAsync(ApiException.VersionConflict());

        Assert.Equal(409, context.Response.StatusCode);
        using var body = JsonDocument.Parse(raw);
        Assert.Equal("VERSION_CONFLICT", body.RootElement.GetProperty("code").GetString());
        Assert.Equal(
            "This record was changed by someone else. Reload to see the latest version.",
            body.RootElement.GetProperty("title").GetString());
    }

    [Fact]
    public async Task A_field_error_is_returned_as_a_400_with_errors_by_field()
    {
        var (context, raw) = await HandleAsync(ApiException.InvalidField("categoryId", "Choose an active category."));

        Assert.Equal(400, context.Response.StatusCode);
        using var body = JsonDocument.Parse(raw);
        Assert.Equal("VALIDATION_FAILED", body.RootElement.GetProperty("code").GetString());
        Assert.Equal(
            "Choose an active category.",
            body.RootElement.GetProperty("errors").GetProperty("categoryId")[0].GetString());
    }
}
