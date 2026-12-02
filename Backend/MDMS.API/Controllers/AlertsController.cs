using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using MDMS.Application.UseCases.Alerts;
using MDMS.Domain.Enums;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[Route("api/alerts")]
public sealed class AlertsController : ApiControllerBase
{
    private readonly IAlertReadService _service;

    public AlertsController(IAlertReadService service) => _service = service;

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
        var error = ValidatePaginationAndSorting(page, pageSize, sortDirection, sortBy, AlertReadService.IsAllowedSortField);
        if (error is not null) return BadRequestProblem(error);
        if (zoneId == Guid.Empty || meterId == Guid.Empty) return BadRequestProblem("ID query parameters must not be empty GUIDs.");
        if (severity.HasValue && !Enum.IsDefined(severity.Value)) return BadRequestProblem("Query parameter 'severity' is invalid.");
        if (status.HasValue && !Enum.IsDefined(status.Value)) return BadRequestProblem("Query parameter 'status' is invalid.");

        return Ok(await _service.GetAlertsAsync(
            new AlertQueryParams(zoneId, meterId, severity, status, page, pageSize, search, sortBy, sortDirection),
            cancellationToken));
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(AlertDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAlert(Guid id, CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty) return BadRequestProblem("Route parameter 'id' must be a non-empty GUID.");
        var alert = await _service.GetAlertByIdAsync(id, cancellationToken);
        return alert is null ? NotFoundProblem($"Alert '{id}' was not found.") : Ok(alert);
    }
}
