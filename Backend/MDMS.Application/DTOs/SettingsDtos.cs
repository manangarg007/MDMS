namespace MDMS.Application.DTOs;

public sealed record ZoneSettingsDto(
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
    Guid ConcurrencyToken = default,
    int AbnormalFrequencyMinReadings = 1,
    int AbnormalFrequencyMaxReadings = 100);

public sealed record EnterpriseSettingsDto(
    Guid Id,
    int DataRetentionDays,
    int AutoLogoutMinutes,
    int AuditLogRetentionDays,
    string Timezone,
    string DefaultLanguage,
    string Currency,
    bool DefaultEmailNotifications,
    bool DefaultSmsNotifications,
    Guid ConcurrencyToken = default);

public sealed record UserPreferencesDto(string? Language, string? Theme);

public sealed record UpdateUserPreferencesRequest(string? Language, string? Theme);

public sealed record UserNotificationPreferenceDto(
    Guid UserId,
    bool EmailEnabled,
    bool SmsEnabled);

public sealed record UserProfileDto(
    Guid Id,
    string Code,
    string Name,
    string Email,
    string? Phone,
    string Role,
    string? ZoneName,
    UserNotificationPreferenceDto NotificationPreferences);

public sealed record UpdateZoneSettingsRequest(
    decimal HighConsumptionThreshold,
    decimal LowConsumptionThreshold,
    decimal? LowVoltageThreshold,
    decimal? HighVoltageThreshold,
    bool TamperAlertsEnabled,
    int AbnormalFrequencyMinutes,
    int InactiveMeterHours,
    bool EmailNotifications,
    bool SmsNotifications,
    Guid? ConcurrencyToken = null,
    int? AbnormalFrequencyMinReadings = null,
    int? AbnormalFrequencyMaxReadings = null);

public sealed record UpdateEnterpriseSettingsRequest(
    int DataRetentionDays,
    int AutoLogoutMinutes,
    int AuditLogRetentionDays,
    string Timezone,
    string DefaultLanguage,
    string Currency,
    bool DefaultEmailNotifications,
    bool DefaultSmsNotifications,
    Guid? ConcurrencyToken = null);

public sealed record UpdateUserProfileRequest(
    string Name,
    string Email,
    string? Phone);

public sealed record UpdateNotificationPreferencesRequest(
    bool EmailEnabled,
    bool SmsEnabled);
