using System.Buffers.Binary;
using MDMS.Application.Common.Interfaces;
using MDMS.Domain.Entities;
using MDMS.Domain.Common;
using MDMS.Domain.Enums;
using MDMS.Infrastructure.Security;
using MDMS.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace MDMS.Infrastructure.Persistence;

public sealed class ApplicationDbContext : DbContext, IApplicationDbContext, IPasswordResetTokenRedemption, IOpenAlertStore
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<Zone> Zones => Set<Zone>();
    public DbSet<Meter> Meters => Set<Meter>();
    public DbSet<MeterReading> MeterReadings => Set<MeterReading>();
    public DbSet<Bill> Bills => Set<Bill>();
    public DbSet<BillDay> BillDays => Set<BillDay>();
    public DbSet<PaymentTransaction> PaymentTransactions => Set<PaymentTransaction>();
    public DbSet<Alert> Alerts => Set<Alert>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<NotificationDelivery> NotificationDeliveries => Set<NotificationDelivery>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<ZoneSettings> ZoneSettings => Set<ZoneSettings>();
    public DbSet<EnterpriseSettings> EnterpriseSettings => Set<EnterpriseSettings>();
    public DbSet<UserNotificationPreference> UserNotificationPreferences => Set<UserNotificationPreference>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<BulkCommandRequest> BulkCommandRequests => Set<BulkCommandRequest>();
    public DbSet<MeterCommand> MeterCommands => Set<MeterCommand>();
    public DbSet<MailMessage> MailMessages => Set<MailMessage>();

    IQueryable<User> IApplicationDbContext.Users => Users.AsNoTracking();
    IQueryable<Zone> IApplicationDbContext.Zones => Zones.AsNoTracking();
    IQueryable<Meter> IApplicationDbContext.Meters => Meters.AsNoTracking();
    IQueryable<MeterReading> IApplicationDbContext.MeterReadings => MeterReadings.AsNoTracking();
    IQueryable<Bill> IApplicationDbContext.Bills => Bills.AsNoTracking();
    IQueryable<BillDay> IApplicationDbContext.BillDays => BillDays.AsNoTracking();
    IQueryable<PaymentTransaction> IApplicationDbContext.PaymentTransactions => PaymentTransactions.AsNoTracking();
    IQueryable<Alert> IApplicationDbContext.Alerts => Alerts.AsNoTracking();
    IQueryable<Notification> IApplicationDbContext.Notifications => Notifications.AsNoTracking();
    IQueryable<NotificationDelivery> IApplicationDbContext.NotificationDeliveries => NotificationDeliveries.AsNoTracking();
    IQueryable<AuditLog> IApplicationDbContext.AuditLogs => AuditLogs.AsNoTracking();
    IQueryable<ZoneSettings> IApplicationDbContext.ZoneSettings => ZoneSettings.AsNoTracking();
    IQueryable<EnterpriseSettings> IApplicationDbContext.EnterpriseSettings => EnterpriseSettings.AsNoTracking();
    IQueryable<UserNotificationPreference> IApplicationDbContext.UserNotificationPreferences =>
        UserNotificationPreferences.AsNoTracking();
    IQueryable<PasswordResetToken> IApplicationDbContext.PasswordResetTokens =>
        PasswordResetTokens.AsNoTracking();
    IQueryable<RefreshToken> IApplicationDbContext.RefreshTokens => RefreshTokens.AsNoTracking();
    IQueryable<BulkCommandRequest> IApplicationDbContext.BulkCommandRequests => BulkCommandRequests.AsNoTracking();
    IQueryable<MeterCommand> IApplicationDbContext.MeterCommands => MeterCommands.AsNoTracking();
    IQueryable<MailMessage> IApplicationDbContext.MailMessages =>
        MailMessages.AsNoTracking();

    public void AddEntity<TEntity>(TEntity entity) where TEntity : class =>
        Set<TEntity>().Add(entity);

    public void AddMeterReading(Meter meter, MeterReading reading)
    {
        AddEntity(reading);
        meter.LastReading = reading.ReadingValue;
        meter.LastReadingAtUtc = reading.ReadingTimestampUtc;
    }

    public async Task<bool> TryInsertOpenAlertAsync(Alert alert, CancellationToken cancellationToken = default)
    {
        var entry = Alerts.Add(alert);
        try
        {
            await SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: AlertConfiguration.OpenRuleIndex
            })
        {
            entry.State = EntityState.Detached;
            return false;
        }
    }

    public void UpdateEntity<TEntity>(TEntity entity) where TEntity : class
    {
        if (Entry(entity).State == EntityState.Detached)
        {
            var entry = Set<TEntity>().Update(entity);
            // Profile edits must preserve a password hash upgraded after the profile was read.
            // Credential writes attach first, then assign the new hash so EF detects the change.
            if (entity is User)
                entry.Property(nameof(User.PasswordHash)).IsModified = false;
        }
    }

    public void RemoveEntity<TEntity>(TEntity entity) where TEntity : class
    {
        if (Entry(entity).State == EntityState.Detached)
        {
            Set<TEntity>().Attach(entity);
        }
        Set<TEntity>().Remove(entity);
    }

    public Task<IReadOnlyList<string>> AllocateDisplayCodesAsync(
        string prefix, int minimumDigits, int count, CancellationToken cancellationToken = default) =>
        DisplayCodeAllocator.AllocateAsync(this, prefix, minimumDigits, count, cancellationToken);

    public async Task<bool> TryMarkUsedAsync(
        string tokenHash,
        DateTimeOffset usedAtUtc,
        CancellationToken cancellationToken = default) =>
        await PasswordResetTokens
            .Where(token => token.TokenHash == tokenHash && token.UsedAtUtc == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(token => token.UsedAtUtc, usedAtUtc),
                cancellationToken) == 1;

    public async Task<bool> TryRevokeRefreshTokenAsync(
        string tokenHash, DateTimeOffset revokedAtUtc, CancellationToken cancellationToken = default) =>
        await RefreshTokens.Where(token => token.TokenHash == tokenHash && token.RevokedAtUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(token => token.RevokedAtUtc, revokedAtUtc), cancellationToken) == 1;

    public async Task RevokeRefreshTokenFamilyAsync(
        Guid familyId, DateTimeOffset revokedAtUtc, CancellationToken cancellationToken = default) =>
        await RefreshTokens.Where(token => token.FamilyId == familyId && token.RevokedAtUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(token => token.RevokedAtUtc, revokedAtUtc), cancellationToken);

    public async Task RevokeUserRefreshTokensAsync(
        Guid userId, DateTimeOffset revokedAtUtc, CancellationToken cancellationToken = default) =>
        await RefreshTokens.Where(token => token.UserId == userId && token.RevokedAtUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(token => token.RevokedAtUtc, revokedAtUtc), cancellationToken);

    public override async Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        foreach (var entry in ChangeTracker.Entries().Where(entry => entry.Entity is IConcurrencyTracked))
        {
            var state = entry.State;
            if (state is EntityState.Added or EntityState.Modified)
            {
                entry.Property(nameof(IConcurrencyTracked.ConcurrencyToken)).CurrentValue = Guid.NewGuid();
            }
        }

        var pendingLogs = ChangeTracker.Entries<AuditLog>()
            .Where(entry => entry.State == EntityState.Added && string.IsNullOrEmpty(entry.Entity.Code))
            .Select(entry => entry.Entity)
            .ToArray();

        if (pendingLogs.Length == 0)
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);

        var saved = 0;
        try
        {
            await ExecuteInTransactionAsync(async ct =>
            {
                var codes = await AllocateDisplayCodesAsync("LOG", 4, pendingLogs.Length, ct);
                for (var index = 0; index < pendingLogs.Length; index++)
                    pendingLogs[index].Code = codes[index];

                saved = await base.SaveChangesAsync(false, ct);
            }, cancellationToken);
        }
        catch
        {
            foreach (var log in pendingLogs) log.Code = string.Empty;
            throw;
        }

        if (acceptAllChangesOnSuccess)
            ChangeTracker.AcceptAllChanges();

        return saved;
    }

    public async Task ExecuteInTransactionAsync(
        Func<CancellationToken, Task> action,
        CancellationToken cancellationToken = default)
    {
        if (Database.CurrentTransaction is not null)
        {
            await action(cancellationToken);
            return;
        }

        await using var transaction = await Database.BeginTransactionAsync(cancellationToken);
        await action(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public Task LockBulkCommandRequestAsync(Guid requestId, CancellationToken cancellationToken = default) =>
        Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock({GetBulkCommandLockKey(requestId)})", cancellationToken);

    public Task<T> ExecuteWithBulkCommandLockAsync<T>(
        Guid requestId, Func<CancellationToken, Task<T>> action, CancellationToken cancellationToken)
    {
        var key = GetBulkCommandLockKey(requestId);
        return ExecuteWithSessionLockAsync(
            $"SELECT pg_advisory_lock({key})", $"SELECT pg_advisory_unlock({key})", action, cancellationToken);
    }

    public Task<T> ExecuteWithMeterReadingLockAsync<T>(
        Guid meterId, Func<CancellationToken, Task<T>> action, CancellationToken cancellationToken)
    {
        // PostgreSQL gives the two-integer keys a separate namespace from the batch locks.
        var bytes = meterId.ToByteArray();
        var first = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(0, 4));
        var second = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(4, 4));
        return ExecuteWithSessionLockAsync(
            $"SELECT pg_advisory_lock({first}, {second})", $"SELECT pg_advisory_unlock({first}, {second})",
            action, cancellationToken);
    }

    private async Task<T> ExecuteWithSessionLockAsync<T>(
        FormattableString acquireLock, FormattableString releaseLock,
        Func<CancellationToken, Task<T>> action, CancellationToken cancellationToken)
    {
        await Database.OpenConnectionAsync(cancellationToken);
        try
        {
            // A session lock keeps deliveries serialized across the individual status commits.
            await Database.ExecuteSqlInterpolatedAsync(acquireLock, cancellationToken);
            try
            {
                return await action(cancellationToken);
            }
            finally
            {
                await Database.ExecuteSqlInterpolatedAsync(releaseLock, CancellationToken.None);
            }
        }
        finally
        {
            await Database.CloseConnectionAsync();
        }
    }

    private static long GetBulkCommandLockKey(Guid requestId) =>
        BinaryPrimitives.ReadInt64LittleEndian(requestId.ToByteArray());

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
        modelBuilder.Entity<MdmsIdentityRole>(role =>
        {
            role.ToTable("IdentityRoles");
            role.Property(x => x.Id).HasConversion<string>().HasMaxLength(32).ValueGeneratedNever();
            role.Property(x => x.Name).HasMaxLength(32).IsRequired();
            role.Property(x => x.NormalizedName).HasMaxLength(32).IsRequired();
            role.HasIndex(x => x.NormalizedName).IsUnique();
            role.HasData(Enum.GetValues<UserRole>()
                .Select(id => new MdmsIdentityRole
                {
                    Id = id,
                    Name = id.ToString(),
                    NormalizedName = id.ToString().ToUpperInvariant()
                }));
        });
    }
}
