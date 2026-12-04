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

    void AddEntity<TEntity>(TEntity entity) where TEntity : class;
    void UpdateEntity<TEntity>(TEntity entity) where TEntity : class;
    void RemoveEntity<TEntity>(TEntity entity) where TEntity : class;

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    Task ExecuteInTransactionAsync(
        Func<CancellationToken, Task> action,
        CancellationToken cancellationToken = default) =>
        action(cancellationToken);
}
