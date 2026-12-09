namespace Itabis.Api.Middleware;

/// <summary>The fixed "code" values in the A09 error format. The Angular app reacts to these, not to the text.</summary>
public static class ApiErrorCodes
{
    public const string ValidationFailed = "VALIDATION_FAILED";
    public const string NotFound = "NOT_FOUND";
    public const string VersionConflict = "VERSION_CONFLICT";
    public const string DuplicateAssetTag = "DUPLICATE_ASSET_TAG";
    public const string DuplicateCategoryName = "DUPLICATE_CATEGORY_NAME";
    public const string InternalError = "INTERNAL_ERROR";
}
