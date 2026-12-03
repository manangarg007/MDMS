using MDMS.Domain.Entities;

namespace MDMS.Application.Common.Interfaces;

public interface IApplicationDbContext
{
    IQueryable<User> Users { get; }
    IQueryable<Zone> Zones { get; }
    IQueryable<Meter> Meters { get; }
    IQueryable<MeterReading> MeterReadings { get; }
    IQueryable<Bill> Bills { get; }
    IQueryable<BillDay> BillDays { get; }
    IQueryable<Alert> Alerts { get; }
    IQueryable<Notification> Notifications { get; }
    IQueryable<AuditLog> AuditLogs { get; }
    IQueryable<ZoneSettings> ZoneSettings { get; }
    IQueryable<EnterpriseSettings> EnterpriseSettings { get; }
    IQueryable<UserNotificationPreference> UserNotificationPreferences { get; }
    IQueryable<PasswordResetToken> PasswordResetTokens { get; }
    IQueryable<MailMessage> MailMessages { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
