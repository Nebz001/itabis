using System.ComponentModel.DataAnnotations;
using Itabis.Api.Entities;
using Itabis.Api.Validation;

namespace Itabis.Api.Dtos;

/// <summary>
/// Body of POST /units. The server sets the id, the state (Available), the version and the creation time,
/// and ignores them if they are sent. Properties are nullable so a missing field gives a field error.
/// </summary>
public sealed record CreateUnitRequest
{
    /// <summary>Letters, numbers and hyphens, 3 to 30 characters. Saved in uppercase.</summary>
    [Required(ErrorMessage = "Asset tag is required.")]
    [StringLength(30, MinimumLength = 3, ErrorMessage = "Asset tag must be 3 to 30 characters.")]
    [RegularExpression(@"^[A-Za-z0-9-]+\z", ErrorMessage = "Use only letters, numbers and hyphens.")]
    public string? AssetTag { get; init; }

    [Required(ErrorMessage = "Name is required.")]
    [TrimmedLength(2, 120, ErrorMessage = "Name must be 2 to 120 characters.")]
    public string? Name { get; init; }

    [Required(ErrorMessage = "Choose a category.")]
    public Guid? CategoryId { get; init; }

    [TrimmedLength(0, 500, ErrorMessage = "Description must be 500 characters or fewer.")]
    public string? Description { get; init; }

    [Required(ErrorMessage = "Choose a condition.")]
    [EnumDataType(typeof(AssetCondition), ErrorMessage = "Condition must be Good, Fair or Damaged.")]
    public AssetCondition? Condition { get; init; }
}
