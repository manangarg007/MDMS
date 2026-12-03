using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using MDMS.Domain.Enums;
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
        var roleError = RequireRole(UserRole.EndUser, UserRole.EnterpriseAdmin);
        if (roleError is not null) return roleError;
        if (IsAuthenticated && CurrentUserRole == UserRole.EndUser && CurrentUserId != userId)
            return ForbiddenProblem("End users can only view their own dashboard.");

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
        var roleError = RequireRole(UserRole.ZoneAdmin, UserRole.EnterpriseAdmin);
        if (roleError is not null) return roleError;
        if (IsAuthenticated && CurrentUserRole == UserRole.ZoneAdmin && CurrentUserZoneId != zoneId)
            return ForbiddenProblem("Zone administrators can only view their assigned zone dashboard.");

        if (zoneId == Guid.Empty) return BadRequestProblem("Route parameter 'zoneId' must be a non-empty GUID.");
        if (!Enum.IsDefined(range)) return BadRequestProblem("Query parameter 'range' is invalid.");
        var dashboard = await _service.GetZoneDashboardAsync(zoneId, range, cancellationToken);
        return dashboard is null ? NotFoundProblem($"Zone dashboard for '{zoneId}' was not found.") : Ok(dashboard);
    }

    [HttpGet("enterprise")]
    [ProducesResponseType(typeof(EnterpriseDashboardDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetEnterpriseDashboard(
        [FromQuery] int? year = null,
        [FromQuery] ChartTimeRange range = ChartTimeRange.Month,
        CancellationToken cancellationToken = default)
    {
        var roleError = RequireRole(UserRole.EnterpriseAdmin);
        if (roleError is not null) return roleError;

        if (year is < 2000 or > 2200) return BadRequestProblem("Query parameter 'year' must be between 2000 and 2200.");
        if (!Enum.IsDefined(range)) return BadRequestProblem("Query parameter 'range' is invalid.");
        return Ok(await _service.GetEnterpriseDashboardAsync(year, range, cancellationToken));
    }
}
