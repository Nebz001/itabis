using Itabis.Api.Dtos;

namespace Itabis.Api.Services;

public interface IAssetService
{
    Task<PagedResult<AssetUnitDto>> GetPageAsync(int page, int pageSize, CancellationToken cancellationToken);
}
