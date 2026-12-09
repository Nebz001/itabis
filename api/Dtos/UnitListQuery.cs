using System.ComponentModel.DataAnnotations;
using Itabis.Api.Entities;

namespace Itabis.Api.Dtos;

/// <summary>Query string of GET /units: paging, one search box and three filters.</summary>
public sealed record UnitListQuery
{
    [Range(1, 1_000_000, ErrorMessage = "Page must be 1 or more.")]
    public int Page { get; init; } = 1;

    [Range(1, 100, ErrorMessage = "Page size must be between 1 and 100.")]
    public int PageSize { get; init; } = 20;

    /// <summary>Matches the asset tag, name or description, ignoring case.</summary>
    [StringLength(100, ErrorMessage = "Search text must be 100 characters or fewer.")]
    public string? Search { get; init; }

    public Guid? CategoryId { get; init; }

    [EnumDataType(typeof(AssetState), ErrorMessage = "State is not valid.")]
    public AssetState? State { get; init; }

    [EnumDataType(typeof(AssetCondition), ErrorMessage = "Condition is not valid.")]
    public AssetCondition? Condition { get; init; }
}
