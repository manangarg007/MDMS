using MDMS.Application.Common.Interfaces;
using MDMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace MDMS.Infrastructure.Persistence;

public sealed class ApplicationDbContext : DbContext, IApplicationDbContext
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
    public DbSet<Alert> Alerts => Set<Alert>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<ZoneSettings> ZoneSettings => Set<ZoneSettings>();
    public DbSet<EnterpriseSettings> EnterpriseSettings => Set<EnterpriseSettings>();
    public DbSet<UserNotificationPreference> UserNotificationPreferences => Set<UserNotificationPreference>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();
    public DbSet<MailMessage> MailMessages => Set<MailMessage>();

    IQueryable<User> IApplicationDbContext.Users => Users.AsNoTracking();
    IQueryable<Zone> IApplicationDbContext.Zones => Zones.AsNoTracking();
    IQueryable<Meter> IApplicationDbContext.Meters => Meters.AsNoTracking();
    IQueryable<MeterReading> IApplicationDbContext.MeterReadings => MeterReadings.AsNoTracking();
    IQueryable<Bill> IApplicationDbContext.Bills => Bills.AsNoTracking();
    IQueryable<BillDay> IApplicationDbContext.BillDays => BillDays.AsNoTracking();
    IQueryable<Alert> IApplicationDbContext.Alerts => Alerts.AsNoTracking();
    IQueryable<Notification> IApplicationDbContext.Notifications => Notifications.AsNoTracking();
    IQueryable<AuditLog> IApplicationDbContext.AuditLogs => AuditLogs.AsNoTracking();
    IQueryable<ZoneSettings> IApplicationDbContext.ZoneSettings => ZoneSettings.AsNoTracking();
    IQueryable<EnterpriseSettings> IApplicationDbContext.EnterpriseSettings => EnterpriseSettings.AsNoTracking();
    IQueryable<UserNotificationPreference> IApplicationDbContext.UserNotificationPreferences =>
        UserNotificationPreferences.AsNoTracking();
    IQueryable<PasswordResetToken> IApplicationDbContext.PasswordResetTokens =>
        PasswordResetTokens.AsNoTracking();
    IQueryable<MailMessage> IApplicationDbContext.MailMessages =>
        MailMessages.AsNoTracking();

    public void AddEntity<TEntity>(TEntity entity) where TEntity : class =>
        Set<TEntity>().Add(entity);

    public void UpdateEntity<TEntity>(TEntity entity) where TEntity : class
    {
        if (Entry(entity).State == EntityState.Detached)
        {
            Set<TEntity>().Update(entity);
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

    public async Task ExecuteInTransactionAsync(
        Func<CancellationToken, Task> action,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await action(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
    }
}
