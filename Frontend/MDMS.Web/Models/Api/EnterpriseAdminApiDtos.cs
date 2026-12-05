namespace MDMS.Web.Models.Api;

public sealed record UpdateEnterpriseMeterApiRequest(
    string MeterNumber, Guid OwnerId, Guid? ZoneId, string Address,
    DateOnly InstalledDate, string TariffCategory, decimal LastReading);

public sealed record UpdateEnterpriseUserApiRequest(string Name, string Email, string? Phone, Guid? ZoneId);

public sealed record SetEnterpriseStatusApiRequest(string Status);

public sealed record EnterpriseAuditLogApiDto(
    Guid Id,
    string Code,
    DateTimeOffset TimestampUtc,
    Guid? UserId,
    string UserName,
    string Action,
    string Resource,
    string? ResourceId,
    string Status,
    string? Details);

public sealed record EnterpriseSettingsApiDto(
    Guid Id,
    int DataRetentionDays,
    int AutoLogoutMinutes,
    int AuditLogRetentionDays,
    string Timezone,
    string DefaultLanguage,
    string Currency,
    bool DefaultEmailNotifications,
    bool DefaultSmsNotifications);

public sealed record UpdateEnterpriseSettingsApiRequest(
    int DataRetentionDays,
    int AutoLogoutMinutes,
    int AuditLogRetentionDays,
    string Timezone,
    string DefaultLanguage,
    string Currency,
    bool DefaultEmailNotifications,
    bool DefaultSmsNotifications);
