using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Itabis.Api.Middleware;

/// <summary>Builds every error body in the A09 format: status, code, traceId and (for 400) errors by field.</summary>
public static class ApiProblems
{
    private const string ValidationType = "https://itabis.local/errors/validation";

    public static ProblemDetails FromException(ApiException exception)
    {
        ProblemDetails problem = exception.Errors is null
            ? new ProblemDetails { Title = exception.Message }
            : new ValidationProblemDetails(exception.Errors.ToDictionary(e => e.Key, e => e.Value)) { Title = exception.Message };
        problem.Status = exception.Status;
        problem.Extensions["code"] = exception.Code;
        return problem;
    }

    public static ProblemDetails Unexpected()
        => new()
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "Something went wrong on our side.",
            Extensions = { ["code"] = ApiErrorCodes.InternalError },
        };

    /// <summary>Used for [ApiController] model errors: bad query text, bad JSON, failed validation attributes.</summary>
    public static IActionResult ValidationResponse(ActionContext context)
    {
        var errors = new Dictionary<string, List<string>>();
        foreach (var (key, entry) in context.ModelState)
        {
            foreach (var error in entry.Errors)
            {
                var field = FieldName(key);

                // The text of a JSON error names .NET types, so it is never shown. Say it in plain words instead.
                // A key that starts with "$" is a JSON path, and the body as a whole is always one plain sentence.
                var message = field == "body"
                    ? "The request body is missing or is not valid JSON."
                    : error.Exception is not null || key.StartsWith('$')
                        ? "This value is not valid."
                        : error.ErrorMessage;
                if (!errors.TryGetValue(field, out var list))
                {
                    errors[field] = list = [];
                }

                list.Add(message);
            }
        }

        // When a field is wrong the body also reads as "missing". Keep only the helpful field errors.
        if (errors.Count > 1)
        {
            errors.Remove("body");
        }

        var problem = new ValidationProblemDetails(errors.ToDictionary(e => e.Key, e => e.Value.ToArray()))
        {
            Type = ValidationType,
            Title = "One or more fields are invalid.",
            Status = StatusCodes.Status400BadRequest,
        };
        problem.Extensions["code"] = ApiErrorCodes.ValidationFailed;
        AddTraceId(context.HttpContext, problem);
        return new ObjectResult(problem)
        {
            StatusCode = StatusCodes.Status400BadRequest,
            ContentTypes = { "application/problem+json" },
        };
    }

    public static void AddTraceId(HttpContext httpContext, ProblemDetails problem)
        => problem.Extensions["traceId"] = Activity.Current?.Id ?? httpContext.TraceIdentifier;

    /// <summary>"AssetTag" becomes "assetTag", "$.condition" becomes "condition", and a whole-body error becomes "body".</summary>
    private static string FieldName(string key)
    {
        var name = key.StartsWith("$.", StringComparison.Ordinal) ? key[2..] : key;
        if (name is "" or "$" or "request")
        {
            return "body";
        }

        return string.Join('.', name.Split('.').Select(part => char.ToLowerInvariant(part[0]) + part[1..]));
    }
}
