using Microsoft.AspNetCore.Diagnostics;

namespace Itabis.Api.Middleware;

/// <summary>
/// Turns every exception into an error body. An ApiException keeps its own status and text. Anything else
/// is a 500 with a generic message and a traceId only: no stack trace, SQL or exception text is returned.
/// </summary>
public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var problem = ApiProblems.Unexpected();
        if (exception is ApiException apiException)
        {
            problem = ApiProblems.FromException(apiException);
        }
        else
        {
            logger.LogError(exception, "Unhandled exception");
        }

        ApiProblems.AddTraceId(httpContext, problem);
        httpContext.Response.StatusCode = problem.Status ?? StatusCodes.Status500InternalServerError;
        await httpContext.Response.WriteAsJsonAsync(
            problem, problem.GetType(), options: null, contentType: "application/problem+json", cancellationToken);
        return true;
    }
}
