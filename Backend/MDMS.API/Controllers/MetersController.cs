using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using MDMS.Application.UseCases.Meters;
using MDMS.Domain.Enums;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[Route("api/meters")]
public sealed class MetersController : ApiControllerBase
{
    private readonly IMeterReadService _meterReadService;
    private readonly ILogger<MetersController> _logger;

    public MetersController(IMeterReadService meterReadService, ILogger<MetersController> logger)
    {
        _meterReadService = meterReadService;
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

        _logger.LogDebug("Fetching meters page {Page} (size {PageSize})", page, pageSize);

        var result = await _meterReadService.GetMetersAsync(
            new MeterQueryParams(zoneId, ownerId, page, pageSize, search, status, tariffCategory, sortBy, sortDirection),
            cancellationToken);

        return Ok(result);
    }

    [HttpGet("{id}")]
    [ProducesResponseType(typeof(MeterDetailsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetMeterById(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
        {
            return BadRequestProblem("Route parameter 'id' must be a non-empty GUID.");
        }

        var meter = await _meterReadService.GetMeterByIdAsync(id, cancellationToken);
        if (meter is null)
        {
            return NotFoundProblem($"Meter '{id}' was not found.");
        }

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
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
        {
            return BadRequestProblem("Route parameter 'id' must be a non-empty GUID.");
        }

        if (page < 1)
        {
            return BadRequestProblem("Query parameter 'page' must be greater than or equal to 1.");
        }

        if (pageSize < 1 || pageSize > PaginationBounds.MaxPageSize)
        {
            return BadRequestProblem($"Query parameter 'pageSize' must be between 1 and {PaginationBounds.MaxPageSize}.");
        }

        if (fromUtc.HasValue && toUtc.HasValue && fromUtc.Value > toUtc.Value)
        {
            return BadRequestProblem("Query parameter 'fromUtc' must be earlier than or equal to 'toUtc'.");
        }

        if (!await _meterReadService.MeterExistsAsync(id, cancellationToken))
        {
            return NotFoundProblem($"Meter '{id}' was not found.");
        }

        var readings = await _meterReadService.GetMeterReadingsAsync(
            id,
            new MeterReadingQueryParams(fromUtc, toUtc, page, pageSize),
            cancellationToken);

        return Ok(readings);
    }
}
