using Itabis.Api.Dtos;

namespace Itabis.Api.Services;

public interface IUnitService
{
    Task<PagedResult<UnitDto>> GetPageAsync(UnitListQuery query, CancellationToken cancellationToken);

    /// <exception cref="Middleware.ApiException">404 when the unit does not exist.</exception>
    Task<UnitDto> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <exception cref="Middleware.ApiException">400 for an unknown or inactive category, 409 for a duplicate tag.</exception>
    Task<UnitDto> CreateAsync(CreateUnitRequest request, CancellationToken cancellationToken);

    /// <exception cref="Middleware.ApiException">404, 400 for an inactive new category, 409 for an old version.</exception>
    Task<UnitDto> UpdateAsync(Guid id, UpdateUnitRequest request, CancellationToken cancellationToken);
}
