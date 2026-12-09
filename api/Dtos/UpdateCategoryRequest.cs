using System.ComponentModel.DataAnnotations;
using Itabis.Api.Validation;

namespace Itabis.Api.Dtos;

/// <summary>Body of PUT /categories/{id}. Setting IsActive to false hides the category when adding units.</summary>
public sealed record UpdateCategoryRequest
{
    [Required(ErrorMessage = "Name is required.")]
    [TrimmedLength(2, 100, ErrorMessage = "Name must be 2 to 100 characters.")]
    public string? Name { get; init; }

    [TrimmedLength(0, 500, ErrorMessage = "Description must be 500 characters or fewer.")]
    public string? Description { get; init; }

    [Required(ErrorMessage = "Active is required.")]
    public bool? IsActive { get; init; }
}
