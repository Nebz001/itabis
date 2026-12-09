using Itabis.Api.Dtos;

namespace Itabis.Api.Services;

public interface ICategoryService
{
    Task<PagedResult<CategoryDto>> GetPageAsync(CategoryListQuery query, CancellationToken cancellationToken);

    /// <exception cref="Middleware.ApiException">409 when an active category already has this name.</exception>
    Task<CategoryDto> CreateAsync(CreateCategoryRequest request, CancellationToken cancellationToken);

    /// <exception cref="Middleware.ApiException">404, or 409 when the name clashes with another active category.</exception>
    Task<CategoryDto> UpdateAsync(Guid id, UpdateCategoryRequest request, CancellationToken cancellationToken);
}
