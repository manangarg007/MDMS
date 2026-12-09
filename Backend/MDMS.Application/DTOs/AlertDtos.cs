using MDMS.Domain.Enums;

namespace MDMS.Application.DTOs;

public sealed record AlertDto(
    Guid Id,
    string Code,
    Guid ZoneId,
    string ZoneName,
    Guid? MeterId,
    string? MeterNumber,
    string Title,
    string Message,
    AlertSeverity Severity,
    AlertStatus Status,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? AcknowledgedAtUtc,
    DateTimeOffset? ResolvedAtUtc,
    Guid ConcurrencyToken = default,
    decimal? ConsumptionValue = null,
    decimal? ThresholdValue = null,
    AlertRuleType? RuleType = null,
    decimal? Value = null,
    decimal? RuleThreshold = null,
    string? Note = null,
    Guid? ChangedBy = null,
    DateTimeOffset? ChangedAtUtc = null);

public sealed record AlertQueryParams(
    Guid? ZoneId = null,
    Guid? MeterId = null,
    AlertSeverity? Severity = null,
    AlertStatus? Status = null,
    int Page = 1,
    int PageSize = 10,
    string? Search = null,
    string? SortBy = null,
    string SortDirection = "desc",
    Guid? OwnerId = null,
    bool? IsRead = null);

public sealed record NotificationDto(
    Guid Id,
    string Code,
    Guid UserId,
    NotificationType Type,
    string Title,
    string Message,
    bool IsRead,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? ReadAtUtc);

public sealed record NotificationQueryParams(
    Guid? UserId = null,
    bool? UnreadOnly = null,
    int Page = 1,
    int PageSize = 20);

public sealed record UnreadNotificationCountDto(int UnreadCount);

public sealed record MarkAllNotificationsReadResultDto(int UpdatedCount);

public sealed record SetAlertStatusRequest(
    AlertStatus Status,
    Guid? ConcurrencyToken = null,
    string? Note = null,
    bool RequireNote = false);

public sealed record AlertTransitionRequest(string? Note, Guid? ConcurrencyToken = null);

public sealed record AlertRollupDto(
    int TotalCriticalAlerts,
    IReadOnlyList<AlertZoneRollupDto> Zones);

public sealed record AlertZoneRollupDto(
    Guid ZoneId,
    string ZoneName,
    int CriticalAlertCount,
    IReadOnlyList<string> TopRules);
