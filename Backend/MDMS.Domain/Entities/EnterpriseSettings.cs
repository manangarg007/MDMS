using MDMS.Domain.Common;

namespace MDMS.Domain.Entities;

public sealed class EnterpriseSettings : BaseEntity
{
    public EnterpriseSettings()
    {
    }

    public EnterpriseSettings(Guid id)
    {
        Id = id;
    }

    public int DataRetentionDays { get; set; } = 365;
    public int AutoLogoutMinutes { get; set; } = 30;
    public int AuditLogRetentionDays { get; set; } = 730;
    public string Timezone { get; set; } = "Asia/Kolkata";
    public string DefaultLanguage { get; set; } = "en-IN";
    public string Currency { get; set; } = "INR";
    public bool DefaultEmailNotifications { get; set; } = true;
    public bool DefaultSmsNotifications { get; set; }
}
