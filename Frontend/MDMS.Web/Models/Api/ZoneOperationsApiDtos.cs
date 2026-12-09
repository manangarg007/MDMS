namespace MDMS.Web.Models.Api;

public sealed record ZoneAlertApiDto(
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
    DateTimeOffset? ResolvedAtUtc,
    Guid ConcurrencyToken = default,
    decimal? ConsumptionValue = null,
    decimal? ThresholdValue = null);

public sealed record ZoneSettingsApiDto(
    Guid Id,
    Guid ZoneId,
    string ZoneName,
    decimal HighConsumptionThreshold,
    decimal LowConsumptionThreshold,
    decimal? LowVoltageThreshold,
    decimal? HighVoltageThreshold,
    bool TamperAlertsEnabled,
    int AbnormalFrequencyMinutes,
    int InactiveMeterHours,
    bool EmailNotifications,
    bool SmsNotifications,
    Guid ConcurrencyToken = default);

public sealed record UpdateZoneSettingsApiRequest(
    decimal HighConsumptionThreshold,
    decimal LowConsumptionThreshold,
    decimal? LowVoltageThreshold,
    decimal? HighVoltageThreshold,
    bool TamperAlertsEnabled,
    int AbnormalFrequencyMinutes,
    int InactiveMeterHours,
    bool EmailNotifications,
    bool SmsNotifications,
    Guid? ConcurrencyToken = null);

public sealed record ZoneAlertsQuery(
    int Page = 1,
    int PageSize = 10,
    string? Search = null,
    string? Severity = null,
    string? Status = null,
    string? SortBy = null,
    string SortDirection = "desc");
