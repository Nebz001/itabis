using Itabis.Api.Entities;

namespace Itabis.Api.Dtos;

/// <summary>One asset unit, as the list and the details page show it (A09 GET /units).</summary>
/// <param name="Version">Send this back when editing. If someone else saved first, the API answers 409.</param>
public sealed record UnitDto(
    Guid Id,
    string AssetTag,
    string Name,
    CategoryRefDto Category,
    string? Description,
    AssetCondition Condition,
    AssetState State,
    uint Version,
    DateTimeOffset CreatedAt);
