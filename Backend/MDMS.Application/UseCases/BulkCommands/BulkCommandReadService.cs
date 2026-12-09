using MDMS.Application.Common.Exceptions;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using MDMS.Domain.Enums;

namespace MDMS.Application.UseCases.BulkCommands;

public sealed class BulkCommandReadService : IBulkCommandReadService
{
    private static readonly HashSet<string> AllowedRequestSortFields = new(StringComparer.OrdinalIgnoreCase)
    {
        "createdat",
        "commandtype",
        "status",
        "totalcount",
        "succeededcount",
        "failedcount",
        "completedat"
    };

    private static readonly HashSet<string> AllowedCommandSortFields = new(StringComparer.OrdinalIgnoreCase)
    {
        "metercode",
        "meternumber",
        "zonename",
        "status",
        "attemptcount",
        "createdat",
        "completedat"
    };

    private readonly IApplicationDbContext _db;
    private readonly IAsyncQueryableExecutor _executor;
    private readonly ICurrentUser _currentUser;

    public BulkCommandReadService(
        IApplicationDbContext db,
        IAsyncQueryableExecutor executor,
        ICurrentUser currentUser)
    {
        _db = db;
        _executor = executor;
        _currentUser = currentUser;
    }

    public static bool IsAllowedRequestSortField(string? sortBy) =>
        string.IsNullOrWhiteSpace(sortBy) || AllowedRequestSortFields.Contains(sortBy.Trim());

    public static bool IsAllowedCommandSortField(string? sortBy) =>
        string.IsNullOrWhiteSpace(sortBy) || AllowedCommandSortFields.Contains(sortBy.Trim());

    public async Task<PagedResult<BulkCommandRequestSummaryDto>> GetBulkCommandRequestsAsync(
        BulkCommandRequestQueryParams query,
        CancellationToken cancellationToken = default)
    {
        var (_, role, adminZoneId) = BulkCommandScope.EnsureAuthorizedAdmin(_currentUser);
        var (page, pageSize) = PaginationBounds.Clamp(query.Page, query.PageSize);

        var baseQuery = _db.BulkCommandRequests;

        if (role == UserRole.ZoneAdmin)
        {
            baseQuery = baseQuery.Where(r => r.ZoneId == adminZoneId!.Value);
        }
        else if (query.ZoneId.HasValue)
        {
            baseQuery = baseQuery.Where(r => r.ZoneId == query.ZoneId.Value);
        }

        if (query.CommandType.HasValue)
        {
            baseQuery = baseQuery.Where(r => r.CommandType == query.CommandType.Value);
        }

        if (query.Status.HasValue)
        {
            baseQuery = baseQuery.Where(r => r.Status == query.Status.Value);
        }

        if (query.CompletedOnly)
        {
            baseQuery = baseQuery.Where(r => r.CompletedAtUtc != null);
        }

        var desc = PaginationBounds.IsDescending(query.SortDirection);
        var sortKey = query.SortBy?.Trim().ToLowerInvariant() ?? "createdat";

        var sorted = sortKey switch
        {
            "commandtype" => desc ? baseQuery.OrderByDescending(r => r.CommandType) : baseQuery.OrderBy(r => r.CommandType),
            "status" => desc ? baseQuery.OrderByDescending(r => r.Status) : baseQuery.OrderBy(r => r.Status),
            "totalcount" => desc ? baseQuery.OrderByDescending(r => r.TotalCount) : baseQuery.OrderBy(r => r.TotalCount),
            "succeededcount" => desc ? baseQuery.OrderByDescending(r => r.SucceededCount) : baseQuery.OrderBy(r => r.SucceededCount),
            "failedcount" => desc ? baseQuery.OrderByDescending(r => r.FailedCount) : baseQuery.OrderBy(r => r.FailedCount),
            "completedat" => desc ? baseQuery.OrderByDescending(r => r.CompletedAtUtc) : baseQuery.OrderBy(r => r.CompletedAtUtc),
            _ => desc ? baseQuery.OrderByDescending(r => r.CreatedAtUtc) : baseQuery.OrderBy(r => r.CreatedAtUtc)
        };

        var projected = sorted.ThenBy(r => r.Id).Select(r => new BulkCommandRequestSummaryDto(
            r.Id,
            r.CommandType,
            r.Status,
            r.RequestedByUserId,
            r.RequestedByUser.Name,
            r.ZoneId,
            r.Zone != null ? r.Zone.Name : null,
            r.TotalCount,
            r.SucceededCount,
            r.FailedCount,
            r.CreatedAtUtc,
            r.CompletedAtUtc,
            r.ErrorMessage));

        var totalCount = await _executor.CountAsync(projected, cancellationToken);
        var items = await _executor.ToListAsync(
            projected.Skip((page - 1) * pageSize).Take(pageSize),
            cancellationToken);

        return new PagedResult<BulkCommandRequestSummaryDto>(items, totalCount, page, pageSize);
    }

    public async Task<BulkCommandRequestSummaryDto?> GetBulkCommandRequestByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var (_, role, adminZoneId) = BulkCommandScope.EnsureAuthorizedAdmin(_currentUser);

        var summary = await _executor.FirstOrDefaultAsync(
            _db.BulkCommandRequests
                .Where(r => r.Id == id)
                .Select(r => new BulkCommandRequestSummaryDto(
                    r.Id,
                    r.CommandType,
                    r.Status,
                    r.RequestedByUserId,
                    r.RequestedByUser.Name,
                    r.ZoneId,
                    r.Zone != null ? r.Zone.Name : null,
                    r.TotalCount,
                    r.SucceededCount,
                    r.FailedCount,
                    r.CreatedAtUtc,
                    r.CompletedAtUtc,
                    r.ErrorMessage)),
            cancellationToken);

        if (summary is null)
        {
            return null;
        }

        if (role == UserRole.ZoneAdmin && summary.ZoneId != adminZoneId!.Value)
        {
            throw new ForbiddenAccessException(
                "Zone administrators can only view bulk command requests for their assigned zone.");
        }

        return summary;
    }

    public async Task<PagedResult<MeterCommandDto>> GetMeterCommandsAsync(
        Guid bulkCommandRequestId,
        MeterCommandQueryParams query,
        CancellationToken cancellationToken = default)
    {
        var (_, role, adminZoneId) = BulkCommandScope.EnsureAuthorizedAdmin(_currentUser);

        var requestScope = await _executor.FirstOrDefaultAsync(
            _db.BulkCommandRequests
                .Where(r => r.Id == bulkCommandRequestId)
                .Select(r => new { r.Id, r.ZoneId }),
            cancellationToken);

        if (requestScope is null)
        {
            throw new ResourceNotFoundException($"Bulk command request '{bulkCommandRequestId}' was not found.");
        }

        if (role == UserRole.ZoneAdmin && requestScope.ZoneId != adminZoneId!.Value)
        {
            throw new ForbiddenAccessException(
                "Zone administrators can only view meter commands for their assigned zone.");
        }

        var (page, pageSize) = PaginationBounds.Clamp(query.Page, query.PageSize);
        var baseQuery = _db.MeterCommands.Where(c => c.BulkCommandRequestId == bulkCommandRequestId);

        if (query.Status.HasValue)
        {
            baseQuery = baseQuery.Where(c => c.Status == query.Status.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            baseQuery = baseQuery.Where(c =>
                c.Meter.Code.ToLower().Contains(term) ||
                c.Meter.MeterNumber.ToLower().Contains(term) ||
                c.Meter.Zone.Name.ToLower().Contains(term));
        }

        var desc = PaginationBounds.IsDescending(query.SortDirection);
        var sortKey = query.SortBy?.Trim().ToLowerInvariant() ?? "metercode";

        var sorted = sortKey switch
        {
            "meternumber" => desc ? baseQuery.OrderByDescending(c => c.Meter.MeterNumber) : baseQuery.OrderBy(c => c.Meter.MeterNumber),
            "zonename" => desc ? baseQuery.OrderByDescending(c => c.Meter.Zone.Name) : baseQuery.OrderBy(c => c.Meter.Zone.Name),
            "status" => desc ? baseQuery.OrderByDescending(c => c.Status) : baseQuery.OrderBy(c => c.Status),
            "attemptcount" => desc ? baseQuery.OrderByDescending(c => c.AttemptCount) : baseQuery.OrderBy(c => c.AttemptCount),
            "createdat" => desc ? baseQuery.OrderByDescending(c => c.CreatedAtUtc) : baseQuery.OrderBy(c => c.CreatedAtUtc),
            "completedat" => desc ? baseQuery.OrderByDescending(c => c.CompletedAtUtc) : baseQuery.OrderBy(c => c.CompletedAtUtc),
            _ => desc ? baseQuery.OrderByDescending(c => c.Meter.Code) : baseQuery.OrderBy(c => c.Meter.Code)
        };

        var projected = sorted.Select(c => new MeterCommandDto(
            c.Id,
            c.BulkCommandRequestId,
            c.MeterId,
            c.Meter.Code,
            c.Meter.MeterNumber,
            c.Meter.ZoneId,
            c.Meter.Zone.Name,
            c.CommandType,
            c.Status,
            c.AttemptCount,
            c.CreatedAtUtc,
            c.QueuedAtUtc,
            c.StartedAtUtc,
            c.CompletedAtUtc,
            c.ResultPayload,
            c.ErrorMessage));

        var totalCount = await _executor.CountAsync(projected, cancellationToken);
        var items = await _executor.ToListAsync(
            projected.Skip((page - 1) * pageSize).Take(pageSize),
            cancellationToken);

        return new PagedResult<MeterCommandDto>(items, totalCount, page, pageSize);
    }
}
