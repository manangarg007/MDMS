using MDMS.API.Reports;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using MDMS.Application.UseCases.AuditLogs;
using MDMS.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[Route("api/reports")]
public sealed class ReportsController(
    IConsumptionReportService consumption, IAuditLogReadService auditLogs, ICurrentUser currentUser) : ApiControllerBase
{
    [HttpGet("consumption")]
    [ProducesResponseType(typeof(ConsumptionReportDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetConsumption(
        [FromQuery] DateOnly? fromDate, [FromQuery] DateOnly? toDate,
        [FromQuery] ChartTimeRange range, [FromQuery] Guid? meterId, [FromQuery] Guid? zoneId,
        CancellationToken cancellationToken)
    {
        if (!currentUser.IsAuthenticated) return UnauthorizedProblem();
        if (fromDate is null || toDate is null || !Enum.IsDefined(range))
            return BadRequestProblem("Supply fromDate, toDate and a range of Day, Week, Month or Year.");

        return Ok(await consumption.GetConsumptionAsync(
            new(fromDate.Value, toDate.Value, range, meterId, zoneId), cancellationToken));
    }

    [HttpGet("zone-daily-consumption")]
    [ProducesResponseType(typeof(IReadOnlyList<ZoneDailyConsumptionDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetZoneDailyConsumption(
        [FromQuery] DateOnly? fromDate, [FromQuery] DateOnly? toDate,
        CancellationToken cancellationToken)
    {
        var roleError = RequireRole(UserRole.EnterpriseAdmin);
        if (roleError is not null) return roleError;
        if (fromDate is null || toDate is null)
            return BadRequestProblem("Supply fromDate and toDate for the zone daily consumption heat map.");
        if (fromDate > toDate || toDate.Value.DayNumber - fromDate.Value.DayNumber > 30)
            return BadRequestProblem("The heat map date range must include between 1 and 31 days.");

        return Ok(await consumption.GetZoneDailyConsumptionAsync(fromDate.Value, toDate.Value, cancellationToken));
    }

    [HttpGet("audit-logs")]
    [Authorize(Policy = "EnterpriseOnly")]
    public async Task<IActionResult> ExportAuditLogs(
        [FromQuery] string format = "csv",
        [FromQuery] Guid? userId = null,
        [FromQuery] AuditLogStatus? status = null,
        [FromQuery] DateTimeOffset? fromUtc = null,
        [FromQuery] DateTimeOffset? toUtc = null,
        [FromQuery] string? search = null,
        [FromQuery] string? resource = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string sortDirection = "desc",
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAuthenticated) return UnauthorizedProblem();
        if (currentUser.Role != UserRole.EnterpriseAdmin) return ForbiddenProblem();

        var output = format?.Trim().ToLowerInvariant();
        if (output is not ("csv" or "pdf"))
            return BadRequestProblem("Query parameter 'format' must be csv or pdf.");
        if (userId == Guid.Empty)
            return BadRequestProblem("Query parameter 'userId' cannot be an empty GUID.");
        if (status.HasValue && !Enum.IsDefined(status.Value))
            return BadRequestProblem("Query parameter 'status' is invalid.");
        if (fromUtc > toUtc)
            return BadRequestProblem("Query parameter 'fromUtc' must be earlier than or equal to 'toUtc'.");
        var error = ValidatePaginationAndSorting(1, 1, sortDirection, sortBy, AuditLogReadService.IsAllowedSortField);
        if (error is not null) return BadRequestProblem(error);

        var query = new AuditLogQueryParams(userId, status, fromUtc?.ToUniversalTime(), toUtc?.ToUniversalTime(),
            Search: search, SortBy: sortBy, SortDirection: sortDirection, Resource: resource);
        var logs = await auditLogs.GetAuditLogExportAsync(query, cancellationToken);
        return output == "pdf"
            ? File(ReportDocuments.AuditPdf(logs, query, DateTimeOffset.UtcNow), "application/pdf", "audit-logs.pdf")
            : File(ReportDocuments.AuditCsv(logs), "text/csv; charset=utf-8", "audit-logs.csv");
    }
}
