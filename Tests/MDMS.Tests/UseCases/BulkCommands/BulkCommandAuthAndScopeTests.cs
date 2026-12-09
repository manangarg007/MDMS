using MDMS.Application.Common.Exceptions;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.DTOs;
using MDMS.Application.UseCases.BulkCommands;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;

namespace MDMS.Tests.UseCases.BulkCommands;

public sealed class BulkCommandAuthAndScopeTests
{
    [Fact]
    public async Task GetBulkCommandRequestsAsync_ReturnsFiveMostRecentlyCompletedRequestsInZone()
    {
        var zoneId = Guid.NewGuid();
        var requester = new User(Guid.NewGuid()) { Name = "Zone Admin", Role = UserRole.ZoneAdmin, ZoneId = zoneId };
        var db = new InMemoryScopeDbContext([], [requester], []);
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        var requests = Enumerable.Range(0, 6).Select(index => new BulkCommandRequest(Guid.NewGuid())
        {
            RequestedByUser = requester,
            ZoneId = zoneId,
            CompletedAtUtc = start.AddHours(6 - index),
            Status = index == 0 ? MeterCommandStatus.Failed : MeterCommandStatus.Succeeded
        }).ToArray();
        db.BulkCommandRequestStore.AddRange(requests);
        db.BulkCommandRequestStore.Add(new BulkCommandRequest(Guid.NewGuid())
        {
            RequestedByUser = requester, ZoneId = zoneId, Status = MeterCommandStatus.Processing
        });
        db.BulkCommandRequestStore.Add(new BulkCommandRequest(Guid.NewGuid())
        {
            RequestedByUser = requester, ZoneId = Guid.NewGuid(), Status = MeterCommandStatus.Succeeded,
            CompletedAtUtc = start.AddDays(1)
        });

        var service = new BulkCommandReadService(
            db, new InMemoryExecutor(), new TestCurrentUser(true, requester.Id, requester.Name, UserRole.ZoneAdmin, zoneId));

        var result = await service.GetBulkCommandRequestsAsync(
            new BulkCommandRequestQueryParams(PageSize: 5, SortBy: "completedat", CompletedOnly: true));

        Assert.Equal(6, result.TotalCount);
        Assert.Equal(requests.Take(5).Select(request => request.Id), result.Items.Select(request => request.Id));
    }

    [Fact]
    public async Task CreateBulkCommandAsync_WhenZoneAdminTargetsOtherZoneMeter_ThrowsForbidden()
    {
        var ownZoneId = Guid.NewGuid();
        var otherZoneId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var otherMeterId = Guid.NewGuid();

        var ownZone = new Zone(ownZoneId) { Code = "Z01", Name = "Zone 1", Status = ZoneStatus.Active };
        var otherZone = new Zone(otherZoneId) { Code = "Z02", Name = "Zone 2", Status = ZoneStatus.Active };

        var db = new InMemoryScopeDbContext(
            [ownZone, otherZone],
            [new User(adminId) { Name = "Zone Admin", Role = UserRole.ZoneAdmin, Status = UserStatus.Active, ZoneId = ownZoneId }],
            [new Meter(otherMeterId) { Code = "M002", MeterNumber = "MTR-2", ZoneId = otherZoneId, Zone = otherZone, Status = MeterStatus.Active }]);

        var service = new BulkCommandService(
            db,
            new InMemoryExecutor(),
            new TestCurrentUser(true, adminId, "Zone Admin", UserRole.ZoneAdmin, ownZoneId),
            new StubMeterCommandPublisher());

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.CreateBulkCommandAsync(new CreateBulkCommandRequest(MeterCommandType.PingMeter, [otherMeterId])));

        Assert.Empty(db.BulkCommandRequestStore);
        Assert.Empty(db.MeterCommandStore);
    }

    [Fact]
    public async Task CreateBulkCommandAsync_WhenZoneAdminTargetsMixedZones_ThrowsForbidden()
    {
        var ownZoneId = Guid.NewGuid();
        var otherZoneId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var ownMeterId = Guid.NewGuid();
        var otherMeterId = Guid.NewGuid();

        var ownZone = new Zone(ownZoneId) { Code = "Z01", Name = "Zone 1", Status = ZoneStatus.Active };
        var otherZone = new Zone(otherZoneId) { Code = "Z02", Name = "Zone 2", Status = ZoneStatus.Active };

        var db = new InMemoryScopeDbContext(
            [ownZone, otherZone],
            [new User(adminId) { Name = "Zone Admin", Role = UserRole.ZoneAdmin, Status = UserStatus.Active, ZoneId = ownZoneId }],
            [
                new Meter(ownMeterId) { Code = "M001", MeterNumber = "MTR-1", ZoneId = ownZoneId, Zone = ownZone, Status = MeterStatus.Active },
                new Meter(otherMeterId) { Code = "M002", MeterNumber = "MTR-2", ZoneId = otherZoneId, Zone = otherZone, Status = MeterStatus.Active }
            ]);

        var service = new BulkCommandService(
            db,
            new InMemoryExecutor(),
            new TestCurrentUser(true, adminId, "Zone Admin", UserRole.ZoneAdmin, ownZoneId),
            new StubMeterCommandPublisher());

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.CreateBulkCommandAsync(new CreateBulkCommandRequest(MeterCommandType.PingMeter, [ownMeterId, otherMeterId])));

        Assert.Empty(db.BulkCommandRequestStore);
    }

    [Fact]
    public async Task CreateBulkCommandAsync_WhenZoneAdminHasNoZone_ThrowsForbidden()
    {
        var db = new InMemoryScopeDbContext([], [], []);
        var service = new BulkCommandService(
            db,
            new InMemoryExecutor(),
            new TestCurrentUser(true, Guid.NewGuid(), "Zone Admin", UserRole.ZoneAdmin, null),
            new StubMeterCommandPublisher());

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.CreateBulkCommandAsync(new CreateBulkCommandRequest(MeterCommandType.PingMeter, [Guid.NewGuid()])));
    }

    [Fact]
    public async Task CreateBulkCommandAsync_WhenEndUser_ThrowsForbidden()
    {
        var db = new InMemoryScopeDbContext([], [], []);
        var service = new BulkCommandService(
            db,
            new InMemoryExecutor(),
            new TestCurrentUser(true, Guid.NewGuid(), "Customer", UserRole.EndUser, Guid.NewGuid()),
            new StubMeterCommandPublisher());

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.CreateBulkCommandAsync(new CreateBulkCommandRequest(MeterCommandType.PingMeter, [Guid.NewGuid()])));
    }

    [Fact]
    public async Task CreateBulkCommandAsync_WhenEnterpriseAdminTargetsMultipleZones_SucceedsWithNullZoneId()
    {
        var zone1Id = Guid.NewGuid();
        var zone2Id = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var meter1Id = Guid.NewGuid();
        var meter2Id = Guid.NewGuid();

        var zone1 = new Zone(zone1Id) { Code = "Z01", Name = "Zone 1", Status = ZoneStatus.Active };
        var zone2 = new Zone(zone2Id) { Code = "Z02", Name = "Zone 2", Status = ZoneStatus.Active };

        var db = new InMemoryScopeDbContext(
            [zone1, zone2],
            [new User(adminId) { Name = "Enterprise Admin", Role = UserRole.EnterpriseAdmin, Status = UserStatus.Active }],
            [
                new Meter(meter1Id) { Code = "M001", MeterNumber = "MTR-1", ZoneId = zone1Id, Zone = zone1, Status = MeterStatus.Active },
                new Meter(meter2Id) { Code = "M002", MeterNumber = "MTR-2", ZoneId = zone2Id, Zone = zone2, Status = MeterStatus.Active }
            ]);

        var service = new BulkCommandService(
            db,
            new InMemoryExecutor(),
            new TestCurrentUser(true, adminId, "Enterprise Admin", UserRole.EnterpriseAdmin, null),
            new StubMeterCommandPublisher());

        var summary = await service.CreateBulkCommandAsync(
            new CreateBulkCommandRequest(MeterCommandType.RequestLatestReading, [meter1Id, meter2Id]));

        Assert.Null(summary.ZoneId);
        Assert.Equal(2, summary.TotalCount);
        Assert.Equal(2, db.MeterCommandStore.Count);
    }

    [Fact]
    public async Task GetBulkCommandRequestByIdAsync_WhenZoneAdminRequestsOtherZone_ThrowsForbidden()
    {
        var ownZoneId = Guid.NewGuid();
        var otherZoneId = Guid.NewGuid();
        var requestId = Guid.NewGuid();
        var requester = new User(Guid.NewGuid()) { Name = "Other Admin", Role = UserRole.ZoneAdmin, Status = UserStatus.Active, ZoneId = otherZoneId };
        var otherZone = new Zone(otherZoneId) { Code = "Z02", Name = "Zone 2", Status = ZoneStatus.Active };

        var db = new InMemoryScopeDbContext([otherZone], [requester], []);
        db.BulkCommandRequestStore.Add(new BulkCommandRequest(requestId)
        {
            CommandType = MeterCommandType.PingMeter,
            Status = MeterCommandStatus.Pending,
            RequestedByUserId = requester.Id,
            RequestedByUser = requester,
            ZoneId = otherZoneId,
            Zone = otherZone,
            TotalCount = 1
        });

        var readService = new BulkCommandReadService(
            db,
            new InMemoryExecutor(),
            new TestCurrentUser(true, Guid.NewGuid(), "Zone Admin", UserRole.ZoneAdmin, ownZoneId));

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            readService.GetBulkCommandRequestByIdAsync(requestId));
    }

    [Fact]
    public async Task GetMeterCommandsAsync_WhenZoneAdminRequestsOtherZone_ThrowsForbidden()
    {
        var ownZoneId = Guid.NewGuid();
        var otherZoneId = Guid.NewGuid();
        var requestId = Guid.NewGuid();

        var db = new InMemoryScopeDbContext([], [], []);
        db.BulkCommandRequestStore.Add(new BulkCommandRequest(requestId)
        {
            CommandType = MeterCommandType.PingMeter,
            Status = MeterCommandStatus.Pending,
            RequestedByUserId = Guid.NewGuid(),
            ZoneId = otherZoneId,
            TotalCount = 1
        });

        var readService = new BulkCommandReadService(
            db,
            new InMemoryExecutor(),
            new TestCurrentUser(true, Guid.NewGuid(), "Zone Admin", UserRole.ZoneAdmin, ownZoneId));

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            readService.GetMeterCommandsAsync(requestId, new MeterCommandQueryParams()));
    }

    [Fact]
    public async Task GetMeterCommandsAsync_WhenEnterpriseAdminRequestsAnyZone_ReturnsCommands()
    {
        var zoneId = Guid.NewGuid();
        var requestId = Guid.NewGuid();
        var zone = new Zone(zoneId) { Code = "Z01", Name = "Zone 1", Status = ZoneStatus.Active };
        var meter = new Meter(Guid.NewGuid()) { Code = "M001", MeterNumber = "MTR-1", ZoneId = zoneId, Zone = zone, Status = MeterStatus.Active };

        var db = new InMemoryScopeDbContext([zone], [], [meter]);
        db.BulkCommandRequestStore.Add(new BulkCommandRequest(requestId)
        {
            CommandType = MeterCommandType.PingMeter,
            Status = MeterCommandStatus.Pending,
            RequestedByUserId = Guid.NewGuid(),
            ZoneId = zoneId,
            Zone = zone,
            TotalCount = 1
        });
        db.MeterCommandStore.Add(new MeterCommand(Guid.NewGuid())
        {
            BulkCommandRequestId = requestId,
            MeterId = meter.Id,
            Meter = meter,
            CommandType = MeterCommandType.PingMeter,
            Status = MeterCommandStatus.Pending
        });

        var readService = new BulkCommandReadService(
            db,
            new InMemoryExecutor(),
            new TestCurrentUser(true, Guid.NewGuid(), "Enterprise Admin", UserRole.EnterpriseAdmin, null));

        var result = await readService.GetMeterCommandsAsync(requestId, new MeterCommandQueryParams());

        Assert.Single(result.Items);
        Assert.Equal("M001", result.Items[0].MeterCode);
    }

    private sealed class InMemoryScopeDbContext : IApplicationDbContext
    {
        public List<Zone> ZoneStore { get; }
        public List<User> UserStore { get; }
        public List<Meter> MeterStore { get; }
        public List<BulkCommandRequest> BulkCommandRequestStore { get; } = [];
        public List<MeterCommand> MeterCommandStore { get; } = [];
        public List<AuditLog> AuditLogStore { get; } = [];

        public InMemoryScopeDbContext(List<Zone> zones, List<User> users, List<Meter> meters)
        {
            ZoneStore = zones;
            UserStore = users;
            MeterStore = meters;
        }

        public IQueryable<User> Users => UserStore.AsQueryable();
        public IQueryable<Zone> Zones => ZoneStore.AsQueryable();
        public IQueryable<Meter> Meters => MeterStore.AsQueryable();
        public IQueryable<MeterReading> MeterReadings => Array.Empty<MeterReading>().AsQueryable();
        public IQueryable<Bill> Bills => Array.Empty<Bill>().AsQueryable();
        public IQueryable<BillDay> BillDays => Array.Empty<BillDay>().AsQueryable();
        public IQueryable<Alert> Alerts => Array.Empty<Alert>().AsQueryable();
        public IQueryable<Notification> Notifications => Array.Empty<Notification>().AsQueryable();
        public IQueryable<AuditLog> AuditLogs => AuditLogStore.AsQueryable();
        public IQueryable<ZoneSettings> ZoneSettings => Array.Empty<ZoneSettings>().AsQueryable();
        public IQueryable<EnterpriseSettings> EnterpriseSettings => Array.Empty<EnterpriseSettings>().AsQueryable();
        public IQueryable<UserNotificationPreference> UserNotificationPreferences => Array.Empty<UserNotificationPreference>().AsQueryable();
        public IQueryable<PasswordResetToken> PasswordResetTokens => Array.Empty<PasswordResetToken>().AsQueryable();
        public IQueryable<BulkCommandRequest> BulkCommandRequests => BulkCommandRequestStore.AsQueryable();
        public IQueryable<MeterCommand> MeterCommands => MeterCommandStore.AsQueryable();
        public IQueryable<MailMessage> MailMessages => Array.Empty<MailMessage>().AsQueryable();

        public void AddEntity<TEntity>(TEntity entity) where TEntity : class
        {
            switch (entity)
            {
                case BulkCommandRequest req:
                    BulkCommandRequestStore.Add(req);
                    break;
                case MeterCommand cmd:
                    MeterCommandStore.Add(cmd);
                    break;
                case AuditLog log:
                    AuditLogStore.Add(log);
                    break;
            }
        }

        public void UpdateEntity<TEntity>(TEntity entity) where TEntity : class { }
        public void RemoveEntity<TEntity>(TEntity entity) where TEntity : class { }
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
    }

    private sealed class InMemoryExecutor : IAsyncQueryableExecutor
    {
        public Task<int> CountAsync<T>(IQueryable<T> query, CancellationToken cancellationToken = default) =>
            Task.FromResult(query.Count());
        public Task<T?> FirstOrDefaultAsync<T>(IQueryable<T> query, CancellationToken cancellationToken = default) =>
            Task.FromResult(query.FirstOrDefault());
        public Task<List<T>> ToListAsync<T>(IQueryable<T> query, CancellationToken cancellationToken = default) =>
            Task.FromResult(query.ToList());
        public Task<bool> AnyAsync<T>(IQueryable<T> query, CancellationToken cancellationToken = default) =>
            Task.FromResult(query.Any());
    }

    private sealed record TestCurrentUser(
        bool IsAuthenticated,
        Guid? UserId,
        string UserName,
        UserRole? Role,
        Guid? ZoneId) : ICurrentUser;

    private sealed class StubMeterCommandPublisher : IMeterCommandPublisher
    {
        public Task<bool> PublishAsync(MeterCommandMessage message, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<bool> PublishBatchAsync(IReadOnlyList<MeterCommandMessage> messages, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);
    }
}
