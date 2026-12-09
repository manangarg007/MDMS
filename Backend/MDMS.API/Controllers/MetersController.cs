using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using MDMS.Application.UseCases.Meters;
using MDMS.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[Route("api/meters")]
public sealed class MetersController : ApiControllerBase
{
    private readonly IMeterReadService _meterReadService;
    private readonly IMeterService _meterService;
    private readonly ILogger<MetersController> _logger;

    public MetersController(
        IMeterReadService meterReadService,
        IMeterService meterService,
        ILogger<MetersController> logger)
    {
        _meterReadService = meterReadService;
        _meterService = meterService;
        _logger = logger;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<MeterDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetMeters(
        [FromQuery] Guid? zoneId = null,
        [FromQuery] Guid? ownerId = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? search = null,
        [FromQuery] MeterStatus? status = null,
        [FromQuery] TariffCategory? tariffCategory = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string sortDirection = "asc",
        CancellationToken cancellationToken = default)
    {
        var authError = EnsureReadAuthorized();
        if (authError is not null) return authError;

        var effectiveZoneId = zoneId;
        var effectiveOwnerId = ownerId;
        if (IsAuthenticated)
        {
            if (CurrentUserRole == UserRole.EndUser)
            {
                if (!CurrentUserId.HasValue || (ownerId.HasValue && ownerId.Value != CurrentUserId.Value))
                    return ForbiddenProblem("End users can only view their own meters.");
                if (zoneId.HasValue)
                    return ForbiddenProblem("End users cannot query meters by zone.");
                effectiveOwnerId = CurrentUserId.Value;
            }
            else if (CurrentUserRole == UserRole.ZoneAdmin)
            {
                var scopeError = ScopeZoneAccess(zoneId, out effectiveZoneId);
                if (scopeError is not null) return scopeError;
            }
        }

        var validationError = ValidatePaginationAndSorting(
            page,
            pageSize,
            sortDirection,
            sortBy,
            MeterReadService.IsAllowedSortField);

        if (validationError is not null)
        {
            return BadRequestProblem(validationError);
        }

        var filterError = ValidateMeterFilters(zoneId, ownerId, status, tariffCategory);
        if (filterError is not null) return filterError;

        _logger.LogDebug("Fetching meters page {Page} (size {PageSize})", page, pageSize);

        var result = await _meterReadService.GetMetersAsync(
            new MeterQueryParams(effectiveZoneId, effectiveOwnerId, page, pageSize, search, status, tariffCategory, sortBy, sortDirection),
            cancellationToken);

        return Ok(result);
    }

    [Authorize(Roles = nameof(UserRole.ZoneAdmin))]
    [HttpGet("export")]
    [ProducesResponseType(typeof(IReadOnlyList<MeterDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ExportMeters(
        [FromServices] ICurrentUser currentUser,
        [FromQuery] Guid? zoneId = null,
        [FromQuery] Guid? ownerId = null,
        [FromQuery] string? search = null,
        [FromQuery] MeterStatus? status = null,
        [FromQuery] TariffCategory? tariffCategory = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string sortDirection = "asc",
        [FromServices] IAuditLogService? auditLogService = null,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAuthenticated) return UnauthorizedProblem();
        if (currentUser.Role != UserRole.ZoneAdmin ||
            currentUser.ZoneId is not Guid callerZoneId || callerZoneId == Guid.Empty)
        {
            return ForbiddenProblem("A zone administrator assigned to a zone is required.");
        }

        if (zoneId.HasValue && zoneId != callerZoneId)
        {
            return ForbiddenProblem("Zone administrators can only export meters in their assigned zone.");
        }

        var sortingError = ValidatePaginationAndSorting(1, 10, sortDirection, sortBy, MeterReadService.IsAllowedSortField);
        if (sortingError is not null) return BadRequestProblem(sortingError);
        var filterError = ValidateMeterFilters(zoneId, ownerId, status, tariffCategory);
        if (filterError is not null) return filterError;

        var meters = await _meterReadService.GetMetersForExportAsync(
            new MeterQueryParams(callerZoneId, ownerId, Search: search, Status: status,
                TariffCategory: tariffCategory, SortBy: sortBy, SortDirection: sortDirection),
            cancellationToken);

        if (auditLogService is not null)
        {
            await auditLogService.RecordAsync(
                "ExportMetersCsv",
                "Meter",
                callerZoneId.ToString(),
                $"Exported {meters.Count} meter(s) to CSV.",
                AuditLogStatus.Success,
                cancellationToken);
        }

        return Ok(meters);
    }

    private IActionResult? ValidateMeterFilters(
        Guid? zoneId, Guid? ownerId, MeterStatus? status, TariffCategory? tariffCategory)
    {
        if (status.HasValue && !Enum.IsDefined(status.Value))
        {
            return BadRequestProblem("Query parameter 'status' is invalid.");
        }

        if (tariffCategory.HasValue && !Enum.IsDefined(tariffCategory.Value))
        {
            return BadRequestProblem("Query parameter 'tariffCategory' is invalid.");
        }

        if (zoneId == Guid.Empty)
        {
            return BadRequestProblem("Query parameter 'zoneId' cannot be an empty GUID.");
        }

        if (ownerId == Guid.Empty)
        {
            return BadRequestProblem("Query parameter 'ownerId' cannot be an empty GUID.");
        }

        return null;
    }

    [HttpGet("{id}")]
    [ProducesResponseType(typeof(MeterDetailsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetMeterById(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var authError = EnsureReadAuthorized();
        if (authError is not null) return authError;

        if (id == Guid.Empty)
        {
            return BadRequestProblem("Route parameter 'id' must be a non-empty GUID.");
        }

        var meter = await _meterReadService.GetMeterByIdAsync(id, cancellationToken);
        if (meter is null)
        {
            return NotFoundProblem($"Meter '{id}' was not found.");
        }

        var accessError = CheckMeterAccess(meter);
        if (accessError is not null) return accessError;

        return Ok(meter);
    }

    [HttpGet("{id}/readings")]
    [ProducesResponseType(typeof(PagedResult<MeterReadingDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetMeterReadings(
        Guid id,
        [FromQuery] DateTimeOffset? fromUtc = null,
        [FromQuery] DateTimeOffset? toUtc = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default,
        [FromQuery(Name = "from")] DateTimeOffset? from = null,
        [FromQuery(Name = "to")] DateTimeOffset? to = null,
        [FromQuery] int? limit = null)
    {
        var authError = EnsureReadAuthorized();
        if (authError is not null) return authError;

        if (id == Guid.Empty)
        {
            return BadRequestProblem("Route parameter 'id' must be a non-empty GUID.");
        }

        if (page < 1)
        {
            return BadRequestProblem("Query parameter 'page' must be greater than or equal to 1.");
        }

        var effectivePageSize = limit ?? pageSize;
        if (effectivePageSize < 1 || effectivePageSize > PaginationBounds.MaxPageSize)
        {
            return BadRequestProblem($"Query parameter 'limit' or 'pageSize' must be between 1 and {PaginationBounds.MaxPageSize}.");
        }

        fromUtc = (from ?? fromUtc)?.ToUniversalTime();
        toUtc = (to ?? toUtc)?.ToUniversalTime();
        if (fromUtc.HasValue && toUtc.HasValue && fromUtc.Value > toUtc.Value)
        {
            return BadRequestProblem("Query parameter 'fromUtc' must be earlier than or equal to 'toUtc'.");
        }

        var meter = await _meterReadService.GetMeterByIdAsync(id, cancellationToken);
        if (meter is null)
        {
            return NotFoundProblem($"Meter '{id}' was not found.");
        }

        var accessError = CheckMeterAccess(meter);
        if (accessError is not null) return accessError;

        var readings = await _meterReadService.GetMeterReadingsAsync(
            id,
            new MeterReadingQueryParams(fromUtc, toUtc, page, effectivePageSize),
            cancellationToken);

        return Ok(readings);
    }

    [Authorize(Policy = "ZoneOrEnterprise")]
    [HttpPost]
    [ProducesResponseType(typeof(MeterDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CreateMeter(
        [FromBody] CreateMeterRequest request,
        CancellationToken cancellationToken = default)
    {
        var created = await _meterService.CreateMeterAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetMeterById), new { id = created.Id }, created);
    }

    [Authorize(Policy = "ZoneOrEnterprise")]
    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(MeterDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateMeter(
        Guid id,
        [FromBody] UpdateMeterRequest request,
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
        {
            return BadRequestProblem("Route parameter 'id' must be a non-empty GUID.");
        }

        var updated = await _meterService.UpdateMeterAsync(id, request, cancellationToken);
        return Ok(updated);
    }

    [Authorize(Policy = "ZoneOrEnterprise")]
    [HttpPatch("{id:guid}/status")]
    [ProducesResponseType(typeof(MeterDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetMeterStatus(
        Guid id,
        [FromBody] SetMeterStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
        {
            return BadRequestProblem("Route parameter 'id' must be a non-empty GUID.");
        }

        var updated = await _meterService.SetMeterStatusAsync(id, request, cancellationToken);
        return Ok(updated);
    }

    [Authorize(Roles = nameof(UserRole.ZoneAdmin))]
    [HttpPost("bulk-deactivate")]
    [ProducesResponseType(typeof(BulkOperationResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> BulkDeactivateMeters(
        [FromBody] BulkDeactivateMetersRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await _meterService.BulkDeactivateAsync(request, cancellationToken);
        return Ok(result);
    }

    [Authorize(Roles = nameof(UserRole.ZoneAdmin))]
    [HttpPost("import/validate")]
    [ProducesResponseType(typeof(CsvImportValidationResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> ValidateMetersImport(
        [FromBody] CsvImportValidationRequest<MeterCsvRow> request,
        CancellationToken cancellationToken = default)
    {
        return Ok(await _meterService.ValidateImportAsync(request, cancellationToken));
    }

    [Authorize(Roles = nameof(UserRole.ZoneAdmin))]
    [HttpPost("import/csv")]
    [ProducesResponseType(typeof(CsvImportResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> ImportMetersCsv(
        [FromBody] CsvImportValidationRequest<MeterCsvRow> request,
        CancellationToken cancellationToken = default)
    {
        return Ok(await _meterService.ImportCsvAsync(request, cancellationToken));
    }

    [Authorize(Policy = "ZoneOrEnterprise")]
    [HttpPost("import")]
    [ProducesResponseType(typeof(BatchImportResultDto<MeterDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ImportMeters(
        [FromBody] BatchImportMetersRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await _meterService.ImportMetersAsync(request, cancellationToken);
        return Ok(result);
    }

    private IActionResult? CheckMeterAccess(MeterDetailsDto meter)
    {
        if (!IsAuthenticated) return null;

        return CurrentUserRole switch
        {
            UserRole.EnterpriseAdmin => null,
            UserRole.ZoneAdmin when CurrentUserZoneId == meter.ZoneId => null,
            UserRole.ZoneAdmin => ForbiddenProblem("Zone administrators can only access meters in their assigned zone."),
            UserRole.EndUser when CurrentUserId == meter.OwnerId => null,
            UserRole.EndUser => ForbiddenProblem("End users can only access their own meters."),
            _ => ForbiddenProblem()
        };
    }
}
