using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[Route("api/dashboard")]
public sealed class DashboardController : ApiControllerBase
{
    private readonly IDashboardReadService _service;

    public DashboardController(IDashboardReadService service) => _service = service;

    [HttpGet("end-user")]
    [ProducesResponseType(typeof(EndUserDashboardDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetEndUserDashboard(
        [FromQuery] Guid userId,
        [FromQuery] ChartTimeRange range = ChartTimeRange.Month,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty) return BadRequestProblem("Query parameter 'userId' must be a non-empty GUID.");
        if (!Enum.IsDefined(range)) return BadRequestProblem("Query parameter 'range' is invalid.");
        var dashboard = await _service.GetEndUserDashboardAsync(userId, range, cancellationToken);
        return dashboard is null ? NotFoundProblem($"End-user dashboard for '{userId}' was not found.") : Ok(dashboard);
    }

    [HttpGet("zone/{zoneId:guid}")]
    [ProducesResponseType(typeof(ZoneDashboardDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetZoneDashboard(
        Guid zoneId,
        [FromQuery] ChartTimeRange range = ChartTimeRange.Month,
        CancellationToken cancellationToken = default)
    {
        if (zoneId == Guid.Empty) return BadRequestProblem("Route parameter 'zoneId' must be a non-empty GUID.");
        if (!Enum.IsDefined(range)) return BadRequestProblem("Query parameter 'range' is invalid.");
        var dashboard = await _service.GetZoneDashboardAsync(zoneId, range, cancellationToken);
        return dashboard is null ? NotFoundProblem($"Zone dashboard for '{zoneId}' was not found.") : Ok(dashboard);
    }

    [HttpGet("enterprise")]
    [ProducesResponseType(typeof(EnterpriseDashboardDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetEnterpriseDashboard(
        [FromQuery] int? year = null,
        CancellationToken cancellationToken = default)
    {
        if (year is < 2000 or > 2200) return BadRequestProblem("Query parameter 'year' must be between 2000 and 2200.");
        return Ok(await _service.GetEnterpriseDashboardAsync(year, cancellationToken));
    }
}
