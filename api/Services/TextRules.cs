using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Itabis.Api.Services;

/// <summary>Small text and database-error helpers shared by the services.</summary>
internal static class TextRules
{
    /// <summary>A trimmed description, or null when it is blank.</summary>
    public static string? NullIfBlank(string? text)
        => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    /// <summary>
    /// Makes a user's search text safe for ILIKE: % and _ are plain characters, not wildcards.
    /// The text still goes to the database as a parameter, never joined into SQL.
    /// </summary>
    public static string ContainsPattern(string search)
        => "%" + search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";

    /// <summary>True when the database refused the save because a unique index already has this value.</summary>
    public static bool IsUniqueViolation(DbUpdateException exception, string indexName)
        => exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } postgres
           && postgres.ConstraintName == indexName;
}
