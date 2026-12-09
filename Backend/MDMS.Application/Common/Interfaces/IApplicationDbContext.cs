using System.Globalization;
using System.Numerics;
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
    IQueryable<PaymentTransaction> PaymentTransactions => Array.Empty<PaymentTransaction>().AsQueryable();
    IQueryable<Alert> Alerts { get; }
    IQueryable<Notification> Notifications { get; }
    IQueryable<NotificationDelivery> NotificationDeliveries => Array.Empty<NotificationDelivery>().AsQueryable();
    IQueryable<AuditLog> AuditLogs { get; }
    IQueryable<ZoneSettings> ZoneSettings { get; }
    IQueryable<EnterpriseSettings> EnterpriseSettings { get; }
    IQueryable<UserNotificationPreference> UserNotificationPreferences { get; }
    IQueryable<PasswordResetToken> PasswordResetTokens { get; }
    IQueryable<RefreshToken> RefreshTokens => Array.Empty<RefreshToken>().AsQueryable();
    IQueryable<BulkCommandRequest> BulkCommandRequests => Array.Empty<BulkCommandRequest>().AsQueryable();
    IQueryable<MeterCommand> MeterCommands => Array.Empty<MeterCommand>().AsQueryable();
    IQueryable<MailMessage> MailMessages { get; }

    void AddEntity<TEntity>(TEntity entity) where TEntity : class;
    void UpdateEntity<TEntity>(TEntity entity) where TEntity : class;
    void RemoveEntity<TEntity>(TEntity entity) where TEntity : class;

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>Allocates codes in numeric order within the write transaction.</summary>
    Task<IReadOnlyList<string>> AllocateDisplayCodesAsync(
        string prefix, int minimumDigits, int count, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var codes = prefix switch
        {
            "U" or "ZA" or "E" => Users.Select(user => user.Code),
            "M" => Meters.Select(meter => meter.Code),
            "Z" => Zones.Select(zone => zone.Code),
            "B" => Bills.Select(bill => bill.Code),
            "N" => Notifications.Select(notification => notification.Code),
            "LOG" => AuditLogs.Select(log => log.Code),
            _ => throw new ArgumentException("Unknown display code prefix.", nameof(prefix))
        };

        var highest = codes.Where(code => code.StartsWith(prefix)).AsEnumerable()
            .Select(code => BigInteger.TryParse(code.AsSpan(prefix.Length), NumberStyles.None,
                CultureInfo.InvariantCulture, out var number) ? number : BigInteger.Zero)
            .DefaultIfEmpty()
            .Max();
        IReadOnlyList<string> result = Enumerable.Range(1, count)
            .Select(offset => prefix + (highest + offset).ToString($"D{minimumDigits}", CultureInfo.InvariantCulture))
            .ToArray();
        return Task.FromResult(result);
    }

    Task ExecuteInTransactionAsync(
        Func<CancellationToken, Task> action,
        CancellationToken cancellationToken = default) =>
        action(cancellationToken);

    Task LockBulkCommandRequestAsync(Guid requestId, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    Task<bool> TryRevokeRefreshTokenAsync(string tokenHash, DateTimeOffset revokedAtUtc, CancellationToken cancellationToken = default) =>
        Task.FromException<bool>(new NotSupportedException("Refresh-token storage is not configured."));
    Task RevokeRefreshTokenFamilyAsync(Guid familyId, DateTimeOffset revokedAtUtc, CancellationToken cancellationToken = default) =>
        Task.FromException(new NotSupportedException("Refresh-token storage is not configured."));
    Task RevokeUserRefreshTokensAsync(Guid userId, DateTimeOffset revokedAtUtc, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}
