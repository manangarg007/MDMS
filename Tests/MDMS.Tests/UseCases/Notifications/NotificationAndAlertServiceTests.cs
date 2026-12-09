using MDMS.Application.Common.Exceptions;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.DTOs;
using MDMS.Application.UseCases.Alerts;
using MDMS.Application.UseCases.Notifications;
using MDMS.Domain.Common;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;

namespace MDMS.Tests.UseCases.Notifications;

public sealed class NotificationAndAlertServiceTests
{
    [Fact]
    public async Task NotificationMarkReadAndMarkAllRead_UpdatesOnlyCallerNotifications()
    {
        var userId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        var n1 = new Notification(Guid.NewGuid()) { Code = "N1", UserId = userId, Title = "A", IsRead = false };
        var n2 = new Notification(Guid.NewGuid()) { Code = "N2", UserId = userId, Title = "B", IsRead = false };
        var other = new Notification(Guid.NewGuid()) { Code = "N3", UserId = otherUserId, Title = "C", IsRead = false };

        var db = new InMemoryNotificationAlertDbContext([n1, n2, other], [], []);
        var service = new NotificationService(
            db,
            new InMemoryExecutor(),
            new TestCurrentUser(true, userId, "User", UserRole.EndUser, null));

        var initialCount = await service.GetUnreadCountAsync(userId);
        Assert.Equal(2, initialCount.UnreadCount);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => service.MarkAsReadAsync(other.Id));

        var single = await service.MarkAsReadAsync(n1.Id);
        Assert.True(single.IsRead);
        Assert.NotNull(single.ReadAtUtc);

        var bulk = await service.MarkAllAsReadAsync();
        Assert.Equal(1, bulk.UpdatedCount);
        Assert.True(n2.IsRead);
        Assert.False(other.IsRead);
    }

    [Fact]
    public async Task AlertSetStatus_EnforcesZoneScopeAndUpdatesTimestampsAndAuditLog()
    {
        var zoneA = Guid.NewGuid();
        var zoneB = Guid.NewGuid();
        var alertA = new Alert(Guid.NewGuid()) { Code = "AL1", ZoneId = zoneA, Title = "High usage", Status = AlertStatus.Pending };
        var alertB = new Alert(Guid.NewGuid()) { Code = "AL2", ZoneId = zoneB, Title = "Other zone", Status = AlertStatus.Pending };

        var db = new InMemoryNotificationAlertDbContext(
            [],
            [alertA, alertB],
            [new Zone(zoneA) { Code = "Z01", Name = "Koramangala" }]);
        var service = new AlertService(
            db,
            new InMemoryExecutor(),
            new TestCurrentUser(true, Guid.NewGuid(), "Zone Admin", UserRole.ZoneAdmin, zoneA),
            db);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.SetAlertStatusAsync(alertB.Id, new SetAlertStatusRequest(AlertStatus.Acknowledged, Guid.NewGuid())));

        var ack = await service.SetAlertStatusAsync(alertA.Id, new SetAlertStatusRequest(AlertStatus.Acknowledged, alertA.ConcurrencyToken));
        Assert.Equal(AlertStatus.Acknowledged, ack.Status);
        Assert.NotNull(ack.AcknowledgedAtUtc);
        Assert.Null(ack.ResolvedAtUtc);
        var acknowledgeAudit = Assert.Single(db.AuditLogStore, log => log.Action == "AcknowledgeAlert");
        Assert.Contains("Alert AL1: Pending -> Acknowledged", acknowledgeAudit.Details);
        Assert.DoesNotContain("Note:", acknowledgeAudit.Details);

        var resolved = await service.SetAlertStatusAsync(alertA.Id, new SetAlertStatusRequest(AlertStatus.Resolved, alertA.ConcurrencyToken, "  resolved after review  "));
        Assert.Equal(AlertStatus.Resolved, resolved.Status);
        Assert.NotNull(resolved.ResolvedAtUtc);
        var resolveAudit = Assert.Single(db.AuditLogStore, log => log.Action == "ResolveAlert");
        Assert.Contains("Alert AL1: Acknowledged -> Resolved", resolveAudit.Details);
        Assert.Contains("Note: resolved after review", resolveAudit.Details);
    }

    [Fact]
    public async Task AlertLifecycle_RejectsSkippingAndReopening()
    {
        var zoneId = Guid.NewGuid();
        var alert = new Alert(Guid.NewGuid())
        {
            Code = "AL-LIFE",
            ZoneId = zoneId,
            Status = AlertStatus.Open,
            Severity = AlertSeverity.Critical
        };
        var db = new InMemoryNotificationAlertDbContext([], [alert], [new Zone(zoneId)]);
        var service = new AlertService(
            db,
            new InMemoryExecutor(),
            new TestCurrentUser(true, Guid.NewGuid(), "Zone Admin", UserRole.ZoneAdmin, zoneId),
            db);

        await Assert.ThrowsAsync<DomainValidationException>(() => service.SetAlertStatusAsync(
            alert.Id, new SetAlertStatusRequest(AlertStatus.Resolved, alert.ConcurrencyToken, "skip")));
        await service.SetAlertStatusAsync(
            alert.Id, new SetAlertStatusRequest(AlertStatus.Acknowledged, alert.ConcurrencyToken, "reviewed"));
        await Assert.ThrowsAsync<DomainValidationException>(() => service.SetAlertStatusAsync(
            alert.Id, new SetAlertStatusRequest(AlertStatus.Acknowledged, alert.ConcurrencyToken, "again")));
        await service.SetAlertStatusAsync(
            alert.Id, new SetAlertStatusRequest(AlertStatus.Resolved, alert.ConcurrencyToken, "fixed"));
        Assert.Equal(AlertStatus.Resolved, alert.Status);
        Assert.Equal("fixed", alert.Note);
    }

    [Fact]
    public async Task CriticalRollup_ExcludesResolvedAndReturnsTopRules()
    {
        var zoneId = Guid.NewGuid();
        var zone = new Zone(zoneId) { Name = "North" };
        var db = new InMemoryNotificationAlertDbContext([], [
            new Alert { ZoneId = zoneId, Zone = zone, Severity = AlertSeverity.Critical, Status = AlertStatus.Open, RuleType = AlertRuleType.HighConsumption },
            new Alert { ZoneId = zoneId, Zone = zone, Severity = AlertSeverity.Critical, Status = AlertStatus.Acknowledged, RuleType = AlertRuleType.HighConsumption },
            new Alert { ZoneId = zoneId, Zone = zone, Severity = AlertSeverity.Critical, Status = AlertStatus.Resolved, RuleType = AlertRuleType.InactiveMeter }
        ], [zone]);

        var result = await new AlertReadService(db, new InMemoryExecutor()).GetCriticalRollupAsync();

        Assert.Equal(2, result.TotalCriticalAlerts);
        var summary = Assert.Single(result.Zones);
        Assert.Equal(2, summary.CriticalAlertCount);
        Assert.Equal("HighConsumption", Assert.Single(summary.TopRules));
    }

    [Theory]
    [InlineData(649, false)]
    [InlineData(650, false)]
    [InlineData(651, true)]
    public void HighConsumptionRule_RequiresStrictlyAboveThreshold(int consumption, bool expected)
    {
        Assert.Equal(expected, AlertRuleEvaluator.ShouldCreateAlert(consumption, 650m));
    }

    [Fact]
    public async Task HighConsumptionAlert_UsesZoneThresholdAndCreatesOnlyOneOpenAlert()
    {
        var meter = new Meter { ZoneId = Guid.NewGuid(), OwnerId = Guid.NewGuid(), MeterNumber = "M-42" };
        var db = new InMemoryNotificationAlertDbContext([], [], []);
        db.MeterStore.Add(meter);
        db.ZoneSettingsStore.Add(new ZoneSettings { ZoneId = meter.ZoneId, HighConsumptionThreshold = 650m });
        var service = new AlertService(db, new InMemoryExecutor(), new TestCurrentUser(false, null, "", null, null), db);

        Assert.Null(await service.CreateHighConsumptionAlertAsync(meter.Id, 649m));
        Assert.Null(await service.CreateHighConsumptionAlertAsync(meter.Id, 650m));

        var alert = Assert.IsType<Alert>(await service.CreateHighConsumptionAlertAsync(meter.Id, 651m));
        Assert.Equal(meter.Id, alert.MeterId);
        Assert.Equal(meter.ZoneId, alert.ZoneId);
        Assert.Equal(meter.OwnerId, alert.CustomerId);
        Assert.Equal(AlertStatus.Open, alert.Status);
        Assert.Equal(AlertRuleType.HighConsumption, alert.RuleType);
        Assert.Equal(AlertSeverity.Critical, alert.Severity);
        Assert.Equal(651m, alert.ConsumptionValue);
        Assert.Equal(650m, alert.ThresholdValue);
        Assert.Null(await service.CreateHighConsumptionAlertAsync(meter.Id, 700m));
        Assert.Single(db.AlertStore);
        var notification = Assert.Single(db.NotificationStore);
        Assert.Equal(meter.OwnerId, notification.UserId);
        Assert.Equal(NotificationType.HighConsumption, notification.Type);
        Assert.False(notification.IsRead);

        alert.Status = AlertStatus.Acknowledged;
        Assert.Null(await service.CreateHighConsumptionAlertAsync(meter.Id, 700m));

        alert.Status = AlertStatus.Resolved;
        Assert.NotNull(await service.CreateHighConsumptionAlertAsync(meter.Id, 700m));
        Assert.Equal(2, db.AlertStore.Count);
        Assert.Equal(2, db.NotificationStore.Count);
    }

    [Fact]
    public async Task AlertList_AppliesScopeAndFiltersBeforePagingAndReturnsRuleValues()
    {
        var zone = new Zone();
        var otherZone = new Zone();
        var meter = new Meter { OwnerId = Guid.NewGuid(), MeterNumber = "M-42" };
        var anotherMeter = new Meter { OwnerId = Guid.NewGuid() };
        var openAlert = new Alert
        {
            Zone = zone,
            ZoneId = zone.Id,
            Meter = meter,
            MeterId = meter.Id,
            Status = AlertStatus.Open,
            Severity = AlertSeverity.Warning,
            ConsumptionValue = 651m,
            ThresholdValue = 650m
        };
        var db = new InMemoryNotificationAlertDbContext([], [
            openAlert,
            new Alert { Zone = zone, ZoneId = zone.Id, Meter = anotherMeter, Status = AlertStatus.Open },
            new Alert { Zone = otherZone, ZoneId = otherZone.Id, Status = AlertStatus.Open },
            new Alert { Zone = zone, ZoneId = zone.Id, Meter = meter, Status = AlertStatus.Resolved },
            new Alert { Zone = zone, ZoneId = zone.Id, Meter = meter, Status = AlertStatus.Open, Severity = AlertSeverity.Info }
        ], [zone, otherZone]);
        var service = new AlertReadService(db, new InMemoryExecutor());
        var query = new AlertQueryParams(Severity: AlertSeverity.Warning, Status: AlertStatus.Open, PageSize: 1);

        var enterprise = await service.GetAlertsAsync(query);
        var zoneAdmin = await service.GetAlertsAsync(query with { ZoneId = zone.Id });
        var customer = await service.GetAlertsAsync(query with { OwnerId = meter.OwnerId });
        var pastLastPage = await service.GetAlertsAsync(query with { Page = int.MaxValue, PageSize = 100 });

        Assert.Equal(3, enterprise.TotalCount);
        Assert.Equal(2, zoneAdmin.TotalCount);
        Assert.Equal(1, customer.TotalCount);
        Assert.Single(enterprise.Items);
        Assert.Empty(pastLastPage.Items);
        var item = Assert.Single(customer.Items);
        Assert.Equal(openAlert.Id, item.Id);
        Assert.Equal("M-42", item.MeterNumber);
        Assert.Equal(651m, item.ConsumptionValue);
        Assert.Equal(650m, item.ThresholdValue);
    }

    private sealed record TestCurrentUser(
        bool IsAuthenticated,
        Guid? UserId,
        string UserName,
        UserRole? Role,
        Guid? ZoneId) : ICurrentUser;

    private sealed class InMemoryNotificationAlertDbContext(
        List<Notification> notifications,
        List<Alert> alerts,
        List<Zone> zones) : IApplicationDbContext, IOpenAlertStore
    {
        public List<Notification> NotificationStore { get; } = notifications;
        public List<Alert> AlertStore { get; } = alerts;
        public List<Zone> ZoneStore { get; } = zones;
        public List<AuditLog> AuditLogStore { get; } = [];
        public List<Meter> MeterStore { get; } = [];
        public List<ZoneSettings> ZoneSettingsStore { get; } = [];

        public IQueryable<User> Users => Array.Empty<User>().AsQueryable();
        public IQueryable<Zone> Zones => ZoneStore.AsQueryable();
        public IQueryable<Meter> Meters => MeterStore.AsQueryable();
        public IQueryable<MeterReading> MeterReadings => Array.Empty<MeterReading>().AsQueryable();
        public IQueryable<Bill> Bills => Array.Empty<Bill>().AsQueryable();
        public IQueryable<BillDay> BillDays => Array.Empty<BillDay>().AsQueryable();
        public IQueryable<Alert> Alerts => AlertStore.AsQueryable();
        public IQueryable<Notification> Notifications => NotificationStore.AsQueryable();
        public IQueryable<AuditLog> AuditLogs => AuditLogStore.AsQueryable();
        public IQueryable<ZoneSettings> ZoneSettings => ZoneSettingsStore.AsQueryable();
        public IQueryable<EnterpriseSettings> EnterpriseSettings => Array.Empty<EnterpriseSettings>().AsQueryable();
        public IQueryable<UserNotificationPreference> UserNotificationPreferences =>
            Array.Empty<UserNotificationPreference>().AsQueryable();
        public IQueryable<PasswordResetToken> PasswordResetTokens => Array.Empty<PasswordResetToken>().AsQueryable();
        public IQueryable<MailMessage> MailMessages => Array.Empty<MailMessage>().AsQueryable();

        public void AddEntity<TEntity>(TEntity entity) where TEntity : class
        {
            if (entity is AuditLog log) AuditLogStore.Add(log);
            if (entity is Notification notification) NotificationStore.Add(notification);
        }

        public void UpdateEntity<TEntity>(TEntity entity) where TEntity : class { }
        public void RemoveEntity<TEntity>(TEntity entity) where TEntity : class { }
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);

        public Task<bool> TryInsertOpenAlertAsync(Alert alert, CancellationToken cancellationToken = default)
        {
            AlertStore.Add(alert);
            return Task.FromResult(true);
        }
    }

    private sealed class InMemoryExecutor : IAsyncQueryableExecutor
    {
        public Task<int> CountAsync<T>(IQueryable<T> query, CancellationToken cancellationToken = default) =>
            Task.FromResult(query.Count());

        public Task<List<T>> ToListAsync<T>(IQueryable<T> query, CancellationToken cancellationToken = default) =>
            Task.FromResult(query.ToList());

        public Task<T?> FirstOrDefaultAsync<T>(IQueryable<T> query, CancellationToken cancellationToken = default) =>
            Task.FromResult(query.FirstOrDefault());

        public Task<bool> AnyAsync<T>(IQueryable<T> query, CancellationToken cancellationToken = default) =>
            Task.FromResult(query.Any());
    }
}
