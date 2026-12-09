using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Itabis.Api.Dtos;
using Itabis.Api.Services;

namespace Itabis.Api.Controllers;

// TEMPORARILY ANONYMOUS: login does not exist yet. A11 adds login, and these endpoints must then lose
// [AllowAnonymous] and get an authorization policy (deny by default). Until then they are for local work only.
[AllowAnonymous]
[ApiController]
[Route("api/v1/categories")]
public class CategoriesController(ICategoryService categoryService) : ControllerBase
{
    /// <summary>Lists categories, sorted by name, with search, an active filter and paging.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<CategoryDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<CategoryDto>>> Get([FromQuery] CategoryListQuery query, CancellationToken cancellationToken)
        => Ok(await categoryService.GetPageAsync(query, cancellationToken));

    /// <summary>Adds a category. It starts as active.</summary>
    [HttpPost]
    [ProducesResponseType<CategoryDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CategoryDto>> Create([FromBody] CreateCategoryRequest request, CancellationToken cancellationToken)
    {
        var category = await categoryService.CreateAsync(request, cancellationToken);
        return Created($"/api/v1/categories/{category.Id}", category);
    }

    /// <summary>Edits the name, description or active flag.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<CategoryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CategoryDto>> Update(Guid id, [FromBody] UpdateCategoryRequest request, CancellationToken cancellationToken)
        => Ok(await categoryService.UpdateAsync(id, request, cancellationToken));
}
