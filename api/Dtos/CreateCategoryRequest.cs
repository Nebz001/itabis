using System.ComponentModel.DataAnnotations;
using Itabis.Api.Validation;

namespace Itabis.Api.Dtos;

/// <summary>Body of POST /categories. A new category is always active.</summary>
public sealed record CreateCategoryRequest
{
    [Required(ErrorMessage = "Name is required.")]
    [TrimmedLength(2, 100, ErrorMessage = "Name must be 2 to 100 characters.")]
    public string? Name { get; init; }

    [TrimmedLength(0, 500, ErrorMessage = "Description must be 500 characters or fewer.")]
    public string? Description { get; init; }
}
