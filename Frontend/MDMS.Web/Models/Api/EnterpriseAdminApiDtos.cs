namespace MDMS.Web.Models.Api;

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
