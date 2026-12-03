using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using MDMS.Application.UseCases.Zones;
using MDMS.Domain.Enums;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[Route("api/zones")]
public sealed class ZonesController : ApiControllerBase
{
    private readonly IZoneReadService _zoneReadService;
    private readonly ILogger<ZonesController> _logger;

    public ZonesController(IZoneReadService zoneReadService, ILogger<ZonesController> logger)
    {
        _zoneReadService = zoneReadService;
        _logger = logger;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<ZoneDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetZones(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? search = null,
        [FromQuery] ZoneStatus? status = null,
        [FromQuery] Guid? adminId = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string sortDirection = "asc",
        CancellationToken cancellationToken = default)
    {
        var roleError = RequireRole(UserRole.EnterpriseAdmin);
        if (roleError is not null)
        {
            return roleError;
        }

        var validationError = ValidatePaginationAndSorting(
            page,
            pageSize,
            sortDirection,
            sortBy,
            ZoneReadService.IsAllowedSortField);

        if (validationError is not null)
        {
            return BadRequestProblem(validationError);
        }

        if (status.HasValue && !Enum.IsDefined(status.Value))
        {
            return BadRequestProblem("Query parameter 'status' is invalid.");
        }

        if (adminId == Guid.Empty)
        {
            return BadRequestProblem("Query parameter 'adminId' cannot be an empty GUID.");
        }

        _logger.LogDebug("Fetching zones page {Page} (size {PageSize})", page, pageSize);

        var result = await _zoneReadService.GetZonesAsync(
            new ZoneQueryParams(page, pageSize, search, status, adminId, sortBy, sortDirection),
            cancellationToken);

        return Ok(result);
    }

    [HttpGet("{id}")]
    [ProducesResponseType(typeof(ZoneDetailsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetZoneById(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var roleError = RequireRole(UserRole.EnterpriseAdmin, UserRole.ZoneAdmin);
        if (roleError is not null)
        {
            return roleError;
        }

        if (id == Guid.Empty)
        {
            return BadRequestProblem("Route parameter 'id' must be a non-empty GUID.");
        }

        if (IsAuthenticated && CurrentUserRole == UserRole.ZoneAdmin && CurrentUserZoneId != id)
        {
            return ForbiddenProblem("Zone administrators can only access their assigned zone.");
        }

        var zone = await _zoneReadService.GetZoneByIdAsync(id, cancellationToken);
        if (zone is null)
        {
            return NotFoundProblem($"Zone '{id}' was not found.");
        }

        return Ok(zone);
    }
}
