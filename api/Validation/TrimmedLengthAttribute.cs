using System.ComponentModel.DataAnnotations;

namespace Itabis.Api.Validation;

/// <summary>
/// Checks the length of a string after trimming spaces, so "  A " does not pass a minimum of 2.
/// A missing value passes: add [Required] to reject that.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter)]
public sealed class TrimmedLengthAttribute(int minimumLength, int maximumLength) : ValidationAttribute
{
    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value is null)
        {
            return ValidationResult.Success;
        }

        var length = value is string text ? text.Trim().Length : -1;
        if (length >= minimumLength && length <= maximumLength)
        {
            return ValidationResult.Success;
        }

        var message = ErrorMessage ?? $"{validationContext.DisplayName} must be {minimumLength} to {maximumLength} characters.";
        return new ValidationResult(message, validationContext.MemberName is { } member ? [member] : null);
    }
}
