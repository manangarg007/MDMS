using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using MDMS.Application.UseCases.AuditLogs;
using MDMS.Domain.Enums;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[Route("api/audit-logs")]
public sealed class AuditLogsController : ApiControllerBase
{
    private readonly IAuditLogReadService _service;

    private readonly ICurrentUser _currentUser;

    public AuditLogsController(IAuditLogReadService service, ICurrentUser currentUser)
    {
        _service = service;
        _currentUser = currentUser;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<AuditLogDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAuditLogs(
        [FromQuery] Guid? userId = null,
        [FromQuery] AuditLogStatus? status = null,
        [FromQuery] DateTimeOffset? fromUtc = null,
        [FromQuery] DateTimeOffset? toUtc = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        [FromQuery] string? sortBy = null,
        [FromQuery] string sortDirection = "desc",
        [FromQuery] string? resource = null,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUser.IsAuthenticated) return UnauthorizedProblem();
        if (_currentUser.Role != UserRole.EnterpriseAdmin) return ForbiddenProblem();

        var error = ValidatePaginationAndSorting(page, pageSize, sortDirection, sortBy, AuditLogReadService.IsAllowedSortField);
        if (error is not null) return BadRequestProblem(error);
        if (userId == Guid.Empty) return BadRequestProblem("Query parameter 'userId' cannot be an empty GUID.");
        if (status.HasValue && !Enum.IsDefined(status.Value)) return BadRequestProblem("Query parameter 'status' is invalid.");
        if (fromUtc.HasValue && toUtc.HasValue && fromUtc.Value > toUtc.Value)
            return BadRequestProblem("Query parameter 'fromUtc' must be earlier than or equal to 'toUtc'.");

        return Ok(await _service.GetAuditLogsAsync(
            new AuditLogQueryParams(userId, status, fromUtc?.ToUniversalTime(), toUtc?.ToUniversalTime(), page, pageSize, search, sortBy, sortDirection, resource),
            cancellationToken));
    }
}
