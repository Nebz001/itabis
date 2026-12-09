using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Itabis.Api.Dtos;
using Itabis.Api.Services;

namespace Itabis.Api.Controllers;

// TEMPORARILY ANONYMOUS: login does not exist yet. A11 adds login, and these endpoints must then lose
// [AllowAnonymous] and get an authorization policy (deny by default). Until then they are for local work only.
[AllowAnonymous]
[ApiController]
[Route("api/v1/units")]
public class UnitsController(IUnitService unitService) : ControllerBase
{
    /// <summary>Lists units, sorted by asset tag, with search, filters and paging.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<UnitDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<UnitDto>>> Get([FromQuery] UnitListQuery query, CancellationToken cancellationToken)
        => Ok(await unitService.GetPageAsync(query, cancellationToken));

    /// <summary>Gets one unit.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<UnitDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UnitDto>> GetById(Guid id, CancellationToken cancellationToken)
        => Ok(await unitService.GetAsync(id, cancellationToken));

    /// <summary>Adds a unit. It starts as Available.</summary>
    [HttpPost]
    [ProducesResponseType<UnitDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UnitDto>> Create([FromBody] CreateUnitRequest request, CancellationToken cancellationToken)
    {
        var unit = await unitService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = unit.Id }, unit);
    }

    /// <summary>Edits the name, category, description or condition. Send the version you loaded.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<UnitDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UnitDto>> Update(Guid id, [FromBody] UpdateUnitRequest request, CancellationToken cancellationToken)
        => Ok(await unitService.UpdateAsync(id, request, cancellationToken));
}
