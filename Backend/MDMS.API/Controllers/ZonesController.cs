using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using MDMS.Application.UseCases.Zones;
using MDMS.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[Route("api/zones")]
public sealed class ZonesController : ApiControllerBase
{
    private readonly IZoneReadService _zoneReadService;
    private readonly IZoneService _zoneService;
    private readonly ILogger<ZonesController> _logger;

    public ZonesController(
        IZoneReadService zoneReadService,
        IZoneService zoneService,
        ILogger<ZonesController> logger)
    {
        _zoneReadService = zoneReadService;
        _zoneService = zoneService;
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

    [Authorize(Policy = "EnterpriseOnly")]
    [HttpGet("{id:guid}/deactivation-impact")]
    [ProducesResponseType(typeof(ZoneImpactDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetDeactivationImpact(Guid id, CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
        {
            return BadRequestProblem("Route parameter 'id' must be a non-empty GUID.");
        }

        return Ok(await _zoneService.GetDeactivationImpactAsync(id, cancellationToken));
    }

    [Authorize(Policy = "EnterpriseOnly")]
    [HttpPost]
    [ProducesResponseType(typeof(ZoneDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> CreateZone(
        [FromBody] CreateZoneRequest request,
        CancellationToken cancellationToken = default)
    {
        var created = await _zoneService.CreateZoneAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetZoneById), new { id = created.Id }, created);
    }

    [Authorize(Policy = "EnterpriseOnly")]
    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(ZoneDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateZone(
        Guid id,
        [FromBody] UpdateZoneRequest request,
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
        {
            return BadRequestProblem("Route parameter 'id' must be a non-empty GUID.");
        }

        return Ok(await _zoneService.UpdateZoneAsync(id, request, cancellationToken));
    }

    [Authorize(Policy = "EnterpriseOnly")]
    [HttpPatch("{id:guid}/status")]
    [ProducesResponseType(typeof(ZoneDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetZoneStatus(
        Guid id,
        [FromBody] SetZoneStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
        {
            return BadRequestProblem("Route parameter 'id' must be a non-empty GUID.");
        }

        return Ok(await _zoneService.SetZoneStatusAsync(id, request, cancellationToken));
    }
}
