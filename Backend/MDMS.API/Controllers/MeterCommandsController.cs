using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using MDMS.Application.UseCases.BulkCommands;
using MDMS.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[Route("api/meter-commands")]
[Authorize(Policy = "ZoneOrEnterprise")]
public sealed class MeterCommandsController : ApiControllerBase
{
    private readonly IBulkCommandService _bulkCommandService;
    private readonly IBulkCommandReadService _bulkCommandReadService;
    private readonly ILogger<MeterCommandsController> _logger;

    public MeterCommandsController(
        IBulkCommandService bulkCommandService,
        IBulkCommandReadService bulkCommandReadService,
        ILogger<MeterCommandsController> logger)
    {
        _bulkCommandService = bulkCommandService;
        _bulkCommandReadService = bulkCommandReadService;
        _logger = logger;
    }

    [HttpPost("bulk")]
    [ProducesResponseType(typeof(BulkCommandRequestSummaryDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> CreateBulkCommand(
        [FromBody] CreateBulkCommandRequest request,
        CancellationToken cancellationToken = default)
    {
        var authError = RequireRole(UserRole.ZoneAdmin, UserRole.EnterpriseAdmin);
        if (authError is not null)
        {
            return authError;
        }

        _logger.LogInformation(
            "Submitting bulk meter command {CommandType} for {MeterCount} meter(s)",
            request.CommandType,
            request.MeterIds?.Count ?? 0);

        var created = await _bulkCommandService.CreateBulkCommandAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetBulkCommandRequestById), new { requestId = created.Id }, created);
    }

    [HttpGet("recent")]
    [ProducesResponseType(typeof(PagedResult<BulkCommandRequestSummaryDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRecentBulkCommands(CancellationToken cancellationToken = default)
    {
        var authError = RequireRole(UserRole.ZoneAdmin, UserRole.EnterpriseAdmin);
        if (authError is not null)
        {
            return authError;
        }

        var result = await _bulkCommandReadService.GetBulkCommandRequestsAsync(
            new BulkCommandRequestQueryParams(PageSize: 5, SortBy: "completedat", CompletedOnly: true),
            cancellationToken);

        return Ok(result);
    }

    [HttpGet("{requestId:guid}")]
    [ProducesResponseType(typeof(BulkCommandRequestSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetBulkCommandRequestById(
        Guid requestId,
        CancellationToken cancellationToken = default)
    {
        var authError = RequireRole(UserRole.ZoneAdmin, UserRole.EnterpriseAdmin);
        if (authError is not null)
        {
            return authError;
        }

        var summary = await _bulkCommandReadService.GetBulkCommandRequestByIdAsync(requestId, cancellationToken);
        if (summary is null)
        {
            return NotFoundProblem($"Bulk command request '{requestId}' was not found.");
        }

        return Ok(summary);
    }

    [HttpGet("{requestId:guid}/commands")]
    [ProducesResponseType(typeof(PagedResult<MeterCommandDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetMeterCommands(
        Guid requestId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] MeterCommandStatus? status = null,
        [FromQuery] string? search = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string sortDirection = "asc",
        CancellationToken cancellationToken = default)
    {
        var authError = RequireRole(UserRole.ZoneAdmin, UserRole.EnterpriseAdmin);
        if (authError is not null)
        {
            return authError;
        }

        var validationError = ValidatePaginationAndSorting(
            page,
            pageSize,
            sortDirection,
            sortBy,
            BulkCommandReadService.IsAllowedCommandSortField);

        if (validationError is not null)
        {
            return BadRequestProblem(validationError);
        }

        if (status.HasValue && !Enum.IsDefined(status.Value))
        {
            return BadRequestProblem("Invalid meter command status filter.");
        }

        var result = await _bulkCommandReadService.GetMeterCommandsAsync(
            requestId,
            new MeterCommandQueryParams(page, pageSize, status, search, sortBy, sortDirection),
            cancellationToken);

        return Ok(result);
    }
}
