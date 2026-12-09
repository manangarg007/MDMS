using MDMS.API.Reports;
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
    private readonly ICurrentUser _currentUser;

    public AlertsController(
        IAlertReadService service,
        IAlertService alertService,
        IMeterReadService meterReadService,
        ICurrentUser currentUser)
    {
        _service = service;
        _alertService = alertService;
        _meterReadService = meterReadService;
        _currentUser = currentUser;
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
        [FromQuery] bool? isRead = null,
        CancellationToken cancellationToken = default)
    {
        var authError = EnsureScopedReadAuthorized();
        if (authError is not null) return authError;

        var effectiveZoneId = zoneId;
        Guid? effectiveOwnerId = null;
        if (_currentUser.Role == UserRole.EndUser)
        {
            if (zoneId.HasValue) return ForbiddenProblem("End users cannot query alerts by zone.");
            effectiveOwnerId = _currentUser.UserId;
        }
        else if (_currentUser.Role == UserRole.ZoneAdmin)
        {
            if (zoneId.HasValue && zoneId != _currentUser.ZoneId)
                return ForbiddenProblem("Zone administrators can only access data within their assigned zone.");
            effectiveZoneId = _currentUser.ZoneId;
        }

        var error = ValidatePaginationAndSorting(page, pageSize, sortDirection, sortBy, AlertReadService.IsAllowedSortField);
        if (error is not null) return BadRequestProblem(error);
        if (zoneId == Guid.Empty || meterId == Guid.Empty) return BadRequestProblem("ID query parameters must not be empty GUIDs.");
        if (severity.HasValue && !Enum.IsDefined(severity.Value)) return BadRequestProblem("Query parameter 'severity' is invalid.");
        if (status.HasValue && !Enum.IsDefined(status.Value)) return BadRequestProblem("Query parameter 'status' is invalid.");

        if (isRead.HasValue && _currentUser.Role != UserRole.EndUser)
            return BadRequestProblem("Query parameter 'isRead' is only available to end users.");

        return Ok(await _service.GetAlertsAsync(
            new AlertQueryParams(effectiveZoneId, meterId, severity, status, page, pageSize, search, sortBy, sortDirection, effectiveOwnerId, isRead),
            cancellationToken));
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(AlertDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAlert(Guid id, CancellationToken cancellationToken = default)
    {
        var authError = EnsureScopedReadAuthorized();
        if (authError is not null) return authError;

        if (id == Guid.Empty) return BadRequestProblem("Route parameter 'id' must be a non-empty GUID.");
        var alert = await _service.GetAlertByIdAsync(id, cancellationToken);
        if (alert is null) return NotFoundProblem($"Alert '{id}' was not found.");

        if (_currentUser.Role == UserRole.ZoneAdmin && alert.ZoneId != _currentUser.ZoneId)
        {
            return ForbiddenProblem("Zone administrators can only view alerts within their assigned zone.");
        }

        if (_currentUser.Role == UserRole.EndUser)
        {
            if (!alert.MeterId.HasValue)
            {
                return ForbiddenProblem("End users can only view alerts on their own meters.");
            }

            var meter = await _meterReadService.GetMeterByIdAsync(alert.MeterId.Value, cancellationToken);
            if (meter is null || meter.OwnerId != _currentUser.UserId)
            {
                return ForbiddenProblem("End users can only view alerts on their own meters.");
            }
        }

        return Ok(alert);
    }

    [HttpGet("{id:guid}/pdf")]
    public async Task<IActionResult> GetAlertPdf(Guid id, CancellationToken cancellationToken = default)
    {
        var result = await GetAlert(id, cancellationToken);
        return result is OkObjectResult { Value: AlertDto alert }
            ? File(ReportDocuments.AlertPdf(alert, DateTimeOffset.UtcNow), "application/pdf", $"alert-{id:D}.pdf")
            : result;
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

    [Authorize(Policy = "ZoneOrEnterprise")]
    [HttpPut("{id:guid}/acknowledge")]
    public async Task<IActionResult> Acknowledge(
        Guid id,
        [FromBody] AlertTransitionRequest? request,
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty) return BadRequestProblem("Route parameter 'id' must be a non-empty GUID.");
        if (request is null) return BadRequestProblem("A note is required to acknowledge an alert.");
        return Ok(await _alertService.SetAlertStatusAsync(
            id,
            new SetAlertStatusRequest(AlertStatus.Acknowledged, request.ConcurrencyToken, request.Note, true),
            cancellationToken));
    }

    [Authorize(Policy = "ZoneOrEnterprise")]
    [HttpPut("{id:guid}/resolve")]
    public async Task<IActionResult> Resolve(
        Guid id,
        [FromBody] AlertTransitionRequest? request,
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty) return BadRequestProblem("Route parameter 'id' must be a non-empty GUID.");
        if (request is null) return BadRequestProblem("A note is required to resolve an alert.");
        return Ok(await _alertService.SetAlertStatusAsync(
            id,
            new SetAlertStatusRequest(AlertStatus.Resolved, request.ConcurrencyToken, request.Note, true),
            cancellationToken));
    }

    [Authorize(Policy = "ZoneOrEnterprise")]
    [HttpGet("rollup")]
    public async Task<IActionResult> GetCriticalRollup(CancellationToken cancellationToken = default)
    {
        if (_currentUser.Role == UserRole.ZoneAdmin)
        {
            if (!_currentUser.ZoneId.HasValue) return ForbiddenProblem();
            return Ok(await _service.GetCriticalRollupAsync(_currentUser.ZoneId, cancellationToken));
        }

        if (_currentUser.Role != UserRole.EnterpriseAdmin) return ForbiddenProblem();
        return Ok(await _service.GetCriticalRollupAsync(null, cancellationToken));
    }

    private IActionResult? EnsureScopedReadAuthorized()
    {
        if (!_currentUser.IsAuthenticated) return UnauthorizedProblem();

        return _currentUser.Role switch
        {
            UserRole.EndUser when _currentUser.UserId is Guid userId && userId != Guid.Empty => null,
            UserRole.ZoneAdmin when _currentUser.ZoneId is Guid zoneId && zoneId != Guid.Empty => null,
            UserRole.EnterpriseAdmin => null,
            _ => ForbiddenProblem()
        };
    }
}
