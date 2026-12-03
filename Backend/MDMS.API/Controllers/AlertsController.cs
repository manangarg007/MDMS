using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using MDMS.Application.UseCases.Alerts;
using MDMS.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[Route("api/alerts")]
public sealed class AlertsController : ApiControllerBase
{
    private readonly IAlertReadService _service;
    private readonly IAlertService _alertService;
    private readonly IMeterReadService _meterReadService;

    public AlertsController(
        IAlertReadService service,
        IAlertService alertService,
        IMeterReadService meterReadService)
    {
        _service = service;
        _alertService = alertService;
        _meterReadService = meterReadService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<AlertDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAlerts(
        [FromQuery] Guid? zoneId = null,
        [FromQuery] Guid? meterId = null,
        [FromQuery] AlertSeverity? severity = null,
        [FromQuery] AlertStatus? status = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? sortBy = null,
        [FromQuery] string sortDirection = "desc",
        CancellationToken cancellationToken = default)
    {
        var authError = EnsureReadAuthorized();
        if (authError is not null) return authError;

        var effectiveZoneId = zoneId;
        Guid? effectiveOwnerId = null;
        if (IsAuthenticated)
        {
            if (CurrentUserRole == UserRole.EndUser)
            {
                if (!CurrentUserId.HasValue) return ForbiddenProblem();
                if (zoneId.HasValue) return ForbiddenProblem("End users cannot query alerts by zone.");
                effectiveOwnerId = CurrentUserId.Value;
            }
            else if (CurrentUserRole == UserRole.ZoneAdmin)
            {
                var scopeError = ScopeZoneAccess(zoneId, out effectiveZoneId);
                if (scopeError is not null) return scopeError;
            }
        }

        var error = ValidatePaginationAndSorting(page, pageSize, sortDirection, sortBy, AlertReadService.IsAllowedSortField);
        if (error is not null) return BadRequestProblem(error);
        if (zoneId == Guid.Empty || meterId == Guid.Empty) return BadRequestProblem("ID query parameters must not be empty GUIDs.");
        if (severity.HasValue && !Enum.IsDefined(severity.Value)) return BadRequestProblem("Query parameter 'severity' is invalid.");
        if (status.HasValue && !Enum.IsDefined(status.Value)) return BadRequestProblem("Query parameter 'status' is invalid.");

        return Ok(await _service.GetAlertsAsync(
            new AlertQueryParams(effectiveZoneId, meterId, severity, status, page, pageSize, search, sortBy, sortDirection, effectiveOwnerId),
            cancellationToken));
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(AlertDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAlert(Guid id, CancellationToken cancellationToken = default)
    {
        var authError = EnsureReadAuthorized();
        if (authError is not null) return authError;

        if (id == Guid.Empty) return BadRequestProblem("Route parameter 'id' must be a non-empty GUID.");
        var alert = await _service.GetAlertByIdAsync(id, cancellationToken);
        if (alert is null) return NotFoundProblem($"Alert '{id}' was not found.");

        if (IsAuthenticated)
        {
            if (CurrentUserRole == UserRole.ZoneAdmin && alert.ZoneId != CurrentUserZoneId)
            {
                return ForbiddenProblem("Zone administrators can only view alerts within their assigned zone.");
            }

            if (CurrentUserRole == UserRole.EndUser)
            {
                if (!alert.MeterId.HasValue)
                {
                    return ForbiddenProblem("End users can only view alerts on their own meters.");
                }

                var meter = await _meterReadService.GetMeterByIdAsync(alert.MeterId.Value, cancellationToken);
                if (meter is null || meter.OwnerId != CurrentUserId)
                {
                    return ForbiddenProblem("End users can only view alerts on their own meters.");
                }
            }
        }

        return Ok(alert);
    }

    [Authorize(Policy = "ZoneOrEnterprise")]
    [HttpPatch("{id:guid}/status")]
    [ProducesResponseType(typeof(AlertDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetAlertStatus(
        Guid id,
        [FromBody] SetAlertStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty) return BadRequestProblem("Route parameter 'id' must be a non-empty GUID.");
        return Ok(await _alertService.SetAlertStatusAsync(id, request, cancellationToken));
    }
}
