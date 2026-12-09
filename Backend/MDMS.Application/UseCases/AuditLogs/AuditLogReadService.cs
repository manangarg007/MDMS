using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using MDMS.Domain.Entities;

namespace MDMS.Application.UseCases.AuditLogs;

public sealed class AuditLogReadService : IAuditLogReadService
{
    private static readonly HashSet<string> AllowedSortFields = new(StringComparer.OrdinalIgnoreCase)
    {
        "code", "timestamputc", "username", "action", "resource", "status"
    };

    private readonly IApplicationDbContext _db;
    private readonly IAsyncQueryableExecutor _executor;

    public AuditLogReadService(IApplicationDbContext db, IAsyncQueryableExecutor executor)
    {
        _db = db;
        _executor = executor;
    }

    public static bool IsAllowedSortField(string? sortBy) =>
        string.IsNullOrWhiteSpace(sortBy) || AllowedSortFields.Contains(sortBy.Trim());

    public async Task<PagedResult<AuditLogDto>> GetAuditLogsAsync(
        AuditLogQueryParams query, CancellationToken cancellationToken = default)
    {
        var (page, pageSize) = PaginationBounds.Clamp(query.Page, query.PageSize);
        var sorted = FilterAndSort(query);
        var total = await _executor.CountAsync(sorted, cancellationToken);
        var items = await _executor.ToListAsync(Project(sorted.Skip((page - 1) * pageSize).Take(pageSize)), cancellationToken);
        return new PagedResult<AuditLogDto>(items, total, page, pageSize);
    }

    public async Task<IReadOnlyList<AuditLogDto>> GetAuditLogExportAsync(
        AuditLogQueryParams query, CancellationToken cancellationToken = default) =>
        await _executor.ToListAsync(Project(FilterAndSort(query).ThenBy(log => log.Id)), cancellationToken);

    private static IQueryable<AuditLogDto> Project(IQueryable<AuditLog> logs) =>
        logs.Select(log => new AuditLogDto(
            log.Id,
            log.Code,
            log.TimestampUtc,
            log.UserId,
            log.User != null ? log.User.Name : log.UserName,
            log.Action,
            log.Resource,
            log.ResourceId,
            log.Status,
            log.Details));

    private IOrderedQueryable<AuditLog> FilterAndSort(AuditLogQueryParams query)
    {
        var logs = _db.AuditLogs;
        if (query.UserId.HasValue) logs = logs.Where(l => l.UserId == query.UserId.Value);
        if (query.Status.HasValue) logs = logs.Where(l => l.Status == query.Status.Value);
        if (query.FromUtc.HasValue) logs = logs.Where(l => l.TimestampUtc >= query.FromUtc.Value);
        if (query.ToUtc.HasValue) logs = logs.Where(l => l.TimestampUtc <= query.ToUtc.Value);
        if (!string.IsNullOrWhiteSpace(query.Resource))
        {
            var resource = query.Resource.Trim().ToLowerInvariant();
            logs = logs.Where(l => l.Resource.ToLower() == resource);
        }
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            logs = logs.Where(l => l.Code.ToLower().Contains(term) ||
                                   (l.User != null ? l.User.Name : l.UserName).ToLower().Contains(term) ||
                                   l.Action.ToLower().Contains(term) || l.Resource.ToLower().Contains(term) ||
                                   (l.ResourceId != null && l.ResourceId.ToLower().Contains(term)) ||
                                   (l.Details != null && l.Details.ToLower().Contains(term)));
        }

        var desc = PaginationBounds.IsDescending(query.SortDirection);
        var sort = query.SortBy?.Trim().ToLowerInvariant() ?? "timestamputc";
        return sort switch
        {
            "code" => desc ? logs.OrderByDescending(l => l.Code) : logs.OrderBy(l => l.Code),
            "username" => desc
                ? logs.OrderByDescending(l => l.User != null ? l.User.Name : l.UserName)
                : logs.OrderBy(l => l.User != null ? l.User.Name : l.UserName),
            "action" => desc ? logs.OrderByDescending(l => l.Action) : logs.OrderBy(l => l.Action),
            "resource" => desc ? logs.OrderByDescending(l => l.Resource) : logs.OrderBy(l => l.Resource),
            "status" => desc ? logs.OrderByDescending(l => l.Status) : logs.OrderBy(l => l.Status),
            _ => desc ? logs.OrderByDescending(l => l.TimestampUtc) : logs.OrderBy(l => l.TimestampUtc)
        };
    }
}
