namespace Itabis.Api.Dtos;

/// <summary>One asset category (A09 GET /categories).</summary>
public sealed record CategoryDto(Guid Id, string Name, string? Description, bool IsActive, DateTimeOffset CreatedAt);
