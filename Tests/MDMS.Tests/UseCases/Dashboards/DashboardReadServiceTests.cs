using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using MDMS.Application.UseCases.Dashboards;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;

namespace MDMS.Tests.UseCases.Dashboards;

public sealed class DashboardReadServiceTests
{
    [Theory]
    [InlineData(ChartTimeRange.Day, 24)]
    [InlineData(ChartTimeRange.Week, 7)]
    [InlineData(ChartTimeRange.Month, 5)]
    [InlineData(ChartTimeRange.Year, 12)]
    public async Task GetEndUserDashboardAsync_ReturnsFixedRangeBuckets(
        ChartTimeRange range,
        int expectedPointCount)
    {
        var userId = Guid.NewGuid();
        var meterId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var db = new TestApplicationDbContext(
            new[] { new User(userId) { Name = "Dashboard test user", Role = UserRole.EndUser } }.AsQueryable(),
            new[] { new Meter(meterId) { OwnerId = userId, MeterNumber = "METER-1" } }.AsQueryable(),
            new[] { new MeterReading(Guid.NewGuid())
            {
                MeterId = meterId,
                Consumption = 12.5m,
                ReadingTimestampUtc = now
            } }.AsQueryable());
        var service = new DashboardReadService(db, new InMemoryQueryableExecutor());

        var result = await service.GetEndUserDashboardAsync(userId, range);

        Assert.NotNull(result);
        Assert.Equal(expectedPointCount, result.ConsumptionTrend.Count);
        Assert.Equal(12.5m, result.ConsumptionTrend.Sum(point => point.Value));
        Assert.Equal(12.5m, Assert.Single(result.ConsumptionTrend, point => point.Value != 0m).Value);

        if (range == ChartTimeRange.Month)
        {
            Assert.Equal(
                ["Week 1", "Week 2", "Week 3", "Week 4", "Week 5"],
                result.ConsumptionTrend.Select(point => point.Label));
        }
    }

    [Fact]
    public async Task GetEndUserDashboardAsync_WhenUserHasNoMeters_ReturnsEmptyTrend()
    {
        var userId = Guid.NewGuid();
        var db = new TestApplicationDbContext(
            new[] { new User(userId) { Role = UserRole.EndUser } }.AsQueryable(),
            Array.Empty<Meter>().AsQueryable(),
            Array.Empty<MeterReading>().AsQueryable());
        var service = new DashboardReadService(db, new InMemoryQueryableExecutor());

        var result = await service.GetEndUserDashboardAsync(userId, ChartTimeRange.Month);

        Assert.NotNull(result);
        Assert.Empty(result.ConsumptionTrend);
    }

    [Fact]
    public async Task GetEnterpriseDashboardAsync_ReturnsMapMetricsYearTotalsAndOrgTrend()
    {
        var zoneId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var meterId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        var user = new User(userId) { Name = "Customer", Role = UserRole.EndUser, Status = UserStatus.Active, ZoneId = zoneId };
        var meter = new Meter(meterId) { OwnerId = userId, ZoneId = zoneId, MeterNumber = "MTR-1" };
        var zone = new Zone(zoneId)
        {
            Code = "Z01",
            Name = "Mangalore",
            Latitude = 12.9141,
            Longitude = 74.8560,
            Status = ZoneStatus.Active,
            Meters = [meter],
            Users = [user]
        };
        var reading = new MeterReading(Guid.NewGuid())
        {
            MeterId = meterId,
            Meter = meter,
            Consumption = 42.5m,
            ReadingTimestampUtc = now
        };
        var alert = new Alert(Guid.NewGuid())
        {
            Code = "AL-1",
            ZoneId = zoneId,
            Zone = zone,
            MeterId = meterId,
            Meter = meter,
            Severity = AlertSeverity.Critical,
            Status = AlertStatus.Pending
        };

        var db = new TestApplicationDbContext(
            new[] { user }.AsQueryable(),
            new[] { meter }.AsQueryable(),
            new[] { reading }.AsQueryable(),
            new[] { zone }.AsQueryable(),
            new[] { alert }.AsQueryable());
        var service = new DashboardReadService(db, new InMemoryQueryableExecutor());

        var result = await service.GetEnterpriseDashboardAsync(now.Year, ChartTimeRange.Week);

        var zoneSummary = Assert.Single(result.ZoneConsumption);
        Assert.Equal(12.9141, zoneSummary.Latitude);
        Assert.Equal(74.8560, zoneSummary.Longitude);
        Assert.Equal(1, zoneSummary.UserCount);
        Assert.Equal(1, zoneSummary.CriticalAlerts);
        Assert.Equal(42.5m, zoneSummary.TotalConsumptionKwh);
        Assert.Equal(42.5m, zoneSummary.YearConsumptionKwh);
        Assert.NotNull(result.ConsumptionTrend);
        Assert.Equal(7, result.ConsumptionTrend!.Count);
        Assert.Equal(42.5m, result.ConsumptionTrend.Sum(p => p.Value));
    }

    [Fact]
    public async Task GetEnterpriseDashboardAsync_CountsActiveRegistrationsAndDeactivationsInSelectedYear()
    {
        const int selectedYear = 2025;
        var users = new[]
        {
            new User(Guid.NewGuid(), new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero))
            {
                Status = UserStatus.Active
            },
            new User(Guid.NewGuid(), new DateTimeOffset(2024, 12, 31, 23, 59, 59, TimeSpan.Zero))
            {
                Status = UserStatus.Active
            },
            new User(Guid.NewGuid(), new DateTimeOffset(2024, 6, 1, 0, 0, 0, TimeSpan.Zero))
            {
                Status = UserStatus.Deactivated,
                DeactivatedAtUtc = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero)
            },
            new User(Guid.NewGuid(), new DateTimeOffset(2025, 12, 31, 23, 59, 59, TimeSpan.Zero))
            {
                Status = UserStatus.Deactivated,
                DeactivatedAtUtc = new DateTimeOffset(2025, 12, 31, 23, 59, 59, TimeSpan.Zero)
            },
            new User(Guid.NewGuid(), new DateTimeOffset(2025, 12, 31, 23, 59, 59, TimeSpan.Zero))
            {
                Status = UserStatus.Deactivated,
                DeactivatedAtUtc = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)
            },
            new User(Guid.NewGuid(), new DateTimeOffset(2024, 6, 1, 0, 0, 0, TimeSpan.Zero))
            {
                Status = UserStatus.Deactivated,
                DeactivatedAtUtc = new DateTimeOffset(2024, 12, 31, 23, 59, 59, TimeSpan.Zero)
            }
        };
        var db = new TestApplicationDbContext(
            users.AsQueryable(),
            Array.Empty<Meter>().AsQueryable(),
            Array.Empty<MeterReading>().AsQueryable());
        var service = new DashboardReadService(db, new InMemoryQueryableExecutor());

        var result = await service.GetEnterpriseDashboardAsync(selectedYear, ChartTimeRange.Month);

        Assert.Equal(new UserStatusBreakdownDto(selectedYear, ActiveUsers: 1, DeactivatedUsers: 2), result.UserBreakdown);
    }

    private sealed class TestApplicationDbContext(
        IQueryable<User> users,
        IQueryable<Meter> meters,
        IQueryable<MeterReading> meterReadings,
        IQueryable<Zone>? zones = null,
        IQueryable<Alert>? alerts = null) : IApplicationDbContext
    {
        public IQueryable<User> Users { get; } = users;
        public IQueryable<Meter> Meters { get; } = meters;
        public IQueryable<MeterReading> MeterReadings { get; } = meterReadings;
        public IQueryable<Zone> Zones { get; } = zones ?? Empty<Zone>();
        public IQueryable<Bill> Bills => Empty<Bill>();
        public IQueryable<BillDay> BillDays => Empty<BillDay>();
        public IQueryable<Alert> Alerts { get; } = alerts ?? Empty<Alert>();
        public IQueryable<Notification> Notifications => Empty<Notification>();
        public IQueryable<AuditLog> AuditLogs => Empty<AuditLog>();
        public IQueryable<ZoneSettings> ZoneSettings => Empty<ZoneSettings>();
        public IQueryable<EnterpriseSettings> EnterpriseSettings => Empty<EnterpriseSettings>();
        public IQueryable<UserNotificationPreference> UserNotificationPreferences =>
            Empty<UserNotificationPreference>();
        public IQueryable<PasswordResetToken> PasswordResetTokens => Empty<PasswordResetToken>();
        public IQueryable<MailMessage> MailMessages => Empty<MailMessage>();

        public void AddEntity<TEntity>(TEntity entity) where TEntity : class { }
        public void UpdateEntity<TEntity>(TEntity entity) where TEntity : class { }
        public void RemoveEntity<TEntity>(TEntity entity) where TEntity : class { }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(0);

        private static IQueryable<T> Empty<T>() => Array.Empty<T>().AsQueryable();
    }

    private sealed class InMemoryQueryableExecutor : IAsyncQueryableExecutor
    {
        public Task<int> CountAsync<T>(IQueryable<T> query, CancellationToken cancellationToken = default) =>
            Task.FromResult(query.Count());

        public Task<List<T>> ToListAsync<T>(IQueryable<T> query, CancellationToken cancellationToken = default) =>
            Task.FromResult(query.ToList());

        public Task<T?> FirstOrDefaultAsync<T>(
            IQueryable<T> query,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(query.FirstOrDefault());

        public Task<bool> AnyAsync<T>(IQueryable<T> query, CancellationToken cancellationToken = default) =>
            Task.FromResult(query.Any());
    }
}
