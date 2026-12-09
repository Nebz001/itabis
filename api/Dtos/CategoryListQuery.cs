using System.ComponentModel.DataAnnotations;

namespace Itabis.Api.Dtos;

/// <summary>Query string of GET /categories. Use isActive=true for the category pick list of the unit form.</summary>
public sealed record CategoryListQuery
{
    [Range(1, 1_000_000, ErrorMessage = "Page must be 1 or more.")]
    public int Page { get; init; } = 1;

    [Range(1, 100, ErrorMessage = "Page size must be between 1 and 100.")]
    public int PageSize { get; init; } = 20;

    /// <summary>Matches the name or description, ignoring case.</summary>
    [StringLength(100, ErrorMessage = "Search text must be 100 characters or fewer.")]
    public string? Search { get; init; }

    public bool? IsActive { get; init; }
}
