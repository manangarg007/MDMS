namespace MDMS.Web.Models.Api;

public sealed record EnterpriseDashboardApiDto(
    int TotalZones,
    int ActiveZones,
    int TotalMeters,
    int CriticalAlerts,
    IReadOnlyList<ZoneConsumptionSummaryApiDto> ZoneConsumption,
    IReadOnlyList<EnterpriseAlertApiDto> RecentCriticalAlerts,
    UserStatusBreakdownApiDto UserBreakdown);

public sealed record ZoneConsumptionSummaryApiDto(
    Guid ZoneId,
    string ZoneCode,
    string ZoneName,
    decimal AverageConsumptionKwh,
    decimal TotalConsumptionKwh,
    int MeterCount);

public sealed record UserStatusBreakdownApiDto(int Year, int ActiveUsers, int DeactivatedUsers);

public sealed record EnterpriseAlertApiDto(
    Guid Id,
    string Code,
    Guid ZoneId,
    string ZoneName,
    Guid? MeterId,
    string? MeterNumber,
    string Title,
    string Message,
    string Severity,
    string Status,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? AcknowledgedAtUtc,
    DateTimeOffset? ResolvedAtUtc);

public sealed record EnterpriseUserApiDto(
    Guid Id,
    string Code,
    string Name,
    string Email,
    string? Phone,
    string Role,
    string Status,
    Guid? ZoneId,
    string? ZoneName,
    int MeterCount,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? DeactivatedAtUtc,
    Guid ConcurrencyToken = default);

