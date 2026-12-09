using System.ComponentModel.DataAnnotations;
using Itabis.Api.Entities;
using Itabis.Api.Validation;

namespace Itabis.Api.Dtos;

/// <summary>
/// Body of PUT /units/{id}. The asset tag and the state cannot be changed here and are ignored if sent.
/// </summary>
public sealed record UpdateUnitRequest
{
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

    /// <summary>The version the user loaded. If the unit has changed since, the API answers 409.</summary>
    [Required(ErrorMessage = "Version is required.")]
    public uint? Version { get; init; }
}
