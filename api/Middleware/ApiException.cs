namespace Itabis.Api.Middleware;

/// <summary>
/// An expected failure that services throw (not found, conflict, bad field). GlobalExceptionHandler turns it
/// into the A09 error format. The message is written for the user, never taken from a database error.
/// </summary>
public sealed class ApiException : Exception
{
    private ApiException(int status, string code, string title, IReadOnlyDictionary<string, string[]>? errors = null)
        : base(title)
    {
        Status = status;
        Code = code;
        Errors = errors;
    }

    public int Status { get; }

    public string Code { get; }

    /// <summary>Field errors for a 400, keyed by camelCase field name. Null for other statuses.</summary>
    public IReadOnlyDictionary<string, string[]>? Errors { get; }

    public static ApiException NotFound(string what)
        => new(StatusCodes.Status404NotFound, ApiErrorCodes.NotFound, $"This {what} doesn't exist or was removed.");

    public static ApiException Conflict(string code, string message)
        => new(StatusCodes.Status409Conflict, code, message);

    public static ApiException VersionConflict()
        => Conflict(ApiErrorCodes.VersionConflict, "This record was changed by someone else. Reload to see the latest version.");

    public static ApiException InvalidField(string field, string message)
        => new(
            StatusCodes.Status400BadRequest,
            ApiErrorCodes.ValidationFailed,
            "One or more fields are invalid.",
            new Dictionary<string, string[]> { [field] = [message] });
}
