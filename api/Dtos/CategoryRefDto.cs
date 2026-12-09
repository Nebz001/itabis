namespace Itabis.Api.Dtos;

/// <summary>The category a unit belongs to: just enough to show its name and link back to it.</summary>
public sealed record CategoryRefDto(Guid Id, string Name);
