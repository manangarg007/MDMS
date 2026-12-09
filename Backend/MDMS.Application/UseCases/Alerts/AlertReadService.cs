using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using MDMS.Domain.Enums;

namespace MDMS.Application.UseCases.Alerts;

public sealed class AlertReadService : IAlertReadService
{
    private static readonly HashSet<string> AllowedSortFields = new(StringComparer.OrdinalIgnoreCase)
    {
        "code", "title", "severity", "status", "createdatutc", "zonename"
    };

    private readonly IApplicationDbContext _db;
    private readonly IAsyncQueryableExecutor _executor;

    public AlertReadService(IApplicationDbContext db, IAsyncQueryableExecutor executor)
    {
        _db = db;
        _executor = executor;
    }

    public static bool IsAllowedSortField(string? sortBy) =>
        string.IsNullOrWhiteSpace(sortBy) || AllowedSortFields.Contains(sortBy.Trim());

    public async Task<PagedResult<AlertDto>> GetAlertsAsync(AlertQueryParams query, CancellationToken cancellationToken = default)
    {
        var (page, pageSize) = PaginationBounds.Clamp(query.Page, query.PageSize);
        var alerts = _db.Alerts;
        if (query.ZoneId.HasValue) alerts = alerts.Where(a => a.ZoneId == query.ZoneId.Value);
        if (query.MeterId.HasValue) alerts = alerts.Where(a => a.MeterId == query.MeterId.Value);
        if (query.OwnerId.HasValue) alerts = alerts.Where(a => a.Meter != null && a.Meter.OwnerId == query.OwnerId.Value);
        if (query.Severity.HasValue) alerts = alerts.Where(a => a.Severity == query.Severity.Value);
        if (query.Status.HasValue) alerts = alerts.Where(a => a.Status == query.Status.Value);
        if (query.IsRead.HasValue)
        {
            alerts = query.IsRead.Value
                ? alerts.Where(a => a.AcknowledgedAtUtc != null ||
                    (a.Status != AlertStatus.Pending && a.Status != AlertStatus.Open))
                : alerts.Where(a => a.AcknowledgedAtUtc == null &&
                    (a.Status == AlertStatus.Pending || a.Status == AlertStatus.Open));
        }
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            alerts = alerts.Where(a => a.Code.ToLower().Contains(term) || a.Title.ToLower().Contains(term) ||
                                       a.Message.ToLower().Contains(term) || a.Zone.Name.ToLower().Contains(term) ||
                                       (a.Meter != null && a.Meter.MeterNumber.ToLower().Contains(term)));
        }

        var desc = PaginationBounds.IsDescending(query.SortDirection);
        var sort = query.SortBy?.Trim().ToLowerInvariant() ?? "createdatutc";
        var sorted = sort switch
        {
            "code" => desc ? alerts.OrderByDescending(a => a.Code) : alerts.OrderBy(a => a.Code),
            "title" => desc ? alerts.OrderByDescending(a => a.Title) : alerts.OrderBy(a => a.Title),
            "severity" => desc ? alerts.OrderByDescending(a => a.Severity) : alerts.OrderBy(a => a.Severity),
            "status" => desc ? alerts.OrderByDescending(a => a.Status) : alerts.OrderBy(a => a.Status),
            "zonename" => desc ? alerts.OrderByDescending(a => a.Zone.Name) : alerts.OrderBy(a => a.Zone.Name),
            _ => desc ? alerts.OrderByDescending(a => a.CreatedAtUtc) : alerts.OrderBy(a => a.CreatedAtUtc)
        };
        var total = await _executor.CountAsync(sorted, cancellationToken);
        var offset = (long)(page - 1) * pageSize;
        if (offset >= total)
            return new PagedResult<AlertDto>([], total, page, pageSize);

        var items = await _executor.ToListAsync(sorted.ThenBy(a => a.Id).Skip((int)offset).Take(pageSize)
            .Select(a => new AlertDto(a.Id, a.Code, a.ZoneId, a.Zone.Name, a.MeterId,
                a.Meter != null ? a.Meter.MeterNumber : null, a.Title, a.Message, a.Severity,
                a.Status, a.CreatedAtUtc, a.AcknowledgedAtUtc, a.ResolvedAtUtc, a.ConcurrencyToken,
                a.ConsumptionValue, a.RuleType == AlertRuleType.AbnormalReadingFrequency || a.RuleType == AlertRuleType.InactiveMeter ? null : a.ThresholdValue,
                a.RuleType, a.Value ?? a.ConsumptionValue, a.ThresholdValue,
                a.Note, a.UpdatedBy, a.UpdatedAtUtc)), cancellationToken);
        return new PagedResult<AlertDto>(items, total, page, pageSize);
    }

    public Task<AlertDto?> GetAlertByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _executor.FirstOrDefaultAsync(_db.Alerts.Where(a => a.Id == id)
            .Select(a => new AlertDto(a.Id, a.Code, a.ZoneId, a.Zone.Name, a.MeterId,
                a.Meter != null ? a.Meter.MeterNumber : null, a.Title, a.Message, a.Severity,
                a.Status, a.CreatedAtUtc, a.AcknowledgedAtUtc, a.ResolvedAtUtc, a.ConcurrencyToken,
                a.ConsumptionValue, a.RuleType == AlertRuleType.AbnormalReadingFrequency || a.RuleType == AlertRuleType.InactiveMeter ? null : a.ThresholdValue,
                a.RuleType, a.Value ?? a.ConsumptionValue, a.ThresholdValue,
                a.Note, a.UpdatedBy, a.UpdatedAtUtc)), cancellationToken);

    public async Task<AlertRollupDto> GetCriticalRollupAsync(
        Guid? zoneId = null,
        CancellationToken cancellationToken = default)
    {
        var query = _db.Alerts.Where(a => a.Severity == AlertSeverity.Critical &&
            a.Status != AlertStatus.Resolved);
        if (zoneId.HasValue)
            query = query.Where(a => a.ZoneId == zoneId.Value);

        var alerts = await _executor.ToListAsync(query.Select(a => new
        {
            a.ZoneId,
            ZoneName = a.Zone.Name,
            a.RuleType,
            a.Title
        }), cancellationToken);

        var zones = alerts.GroupBy(a => new { a.ZoneId, a.ZoneName })
            .OrderBy(group => group.Key.ZoneName)
            .Select(group => new AlertZoneRollupDto(
                group.Key.ZoneId,
                group.Key.ZoneName,
                group.Count(),
                group.GroupBy(item => item.RuleType?.ToString() ?? item.Title)
                    .OrderByDescending(rule => rule.Count())
                    .ThenBy(rule => rule.Key)
                    .Take(3)
                    .Select(rule => rule.Key)
                    .ToArray()))
            .ToArray();

        return new AlertRollupDto(alerts.Count, zones);
    }
}
