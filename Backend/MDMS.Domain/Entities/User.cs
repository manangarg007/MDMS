using MDMS.Domain.Common;
using MDMS.Domain.Enums;

namespace MDMS.Domain.Entities;

public sealed class User : BaseEntity, IConcurrencyTracked
{
    public User()
    {
    }

    public User(Guid id)
    {
        Id = id;
    }

    public User(Guid id, DateTimeOffset createdAtUtc)
    {
        Id = id;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid ConcurrencyToken { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? PreferredLanguage { get; set; }
    public string? PreferredTheme { get; set; }
    public UserRole Role { get; set; }
    public UserStatus Status { get; set; } = UserStatus.Active;
    public Guid? ZoneId { get; set; }
    public DateTimeOffset? DeactivatedAtUtc { get; set; }

    public Zone? Zone { get; set; }
    public UserNotificationPreference? NotificationPreference { get; set; }
    public ICollection<Zone> AdministeredZones { get; set; } = new List<Zone>();
    public ICollection<Meter> Meters { get; set; } = new List<Meter>();
    public ICollection<Bill> Bills { get; set; } = new List<Bill>();
    public ICollection<Notification> Notifications { get; set; } = new List<Notification>();
    public ICollection<AuditLog> AuditLogs { get; set; } = new List<AuditLog>();
    public ICollection<PasswordResetToken> PasswordResetTokens { get; set; } = new List<PasswordResetToken>();
    public ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();
}
