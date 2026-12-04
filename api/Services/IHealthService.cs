using Itabis.Api.Dtos;

namespace Itabis.Api.Services;

public interface IHealthService
{
    Task<HealthResponse> CheckAsync(CancellationToken cancellationToken);
}
