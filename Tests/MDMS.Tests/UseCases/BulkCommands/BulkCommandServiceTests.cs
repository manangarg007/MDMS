using MDMS.Application.Common.Interfaces;
using MDMS.Application.DTOs;
using MDMS.Application.UseCases.BulkCommands;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;

namespace MDMS.Tests.UseCases.BulkCommands;

public sealed class BulkCommandServiceTests
{
    [Fact]
    public async Task CreateBulkCommandAsync_PersistsFirst_PublishesPerMeter_AndTransitionsToQueued()
    {
        var zoneId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var meter1Id = Guid.NewGuid();
        var meter2Id = Guid.NewGuid();
        var zone = new Zone(zoneId) { Code = "Z01", Name = "Koramangala", Status = ZoneStatus.Active };

        var db = new InMemoryBulkCommandDbContext(
            [zone],
            [new User(adminId) { Name = "Zone Admin", Role = UserRole.ZoneAdmin, Status = UserStatus.Active, ZoneId = zoneId }],
            [
                new Meter(meter1Id) { Code = "M001", MeterNumber = "MTR-1", ZoneId = zoneId, Zone = zone, Status = MeterStatus.Active },
                new Meter(meter2Id) { Code = "M002", MeterNumber = "MTR-2", ZoneId = zoneId, Zone = zone, Status = MeterStatus.Active }
            ]);

        var publisher = new CapturingPublisher(db, shouldSucceed: true);
        var service = new BulkCommandService(
            db,
            new InMemoryExecutor(),
            new TestCurrentUser(true, adminId, "Zone Admin", UserRole.ZoneAdmin, zoneId),
            publisher);

        var result = await service.CreateBulkCommandAsync(
            new CreateBulkCommandRequest(MeterCommandType.PingMeter, [meter1Id, meter2Id, meter1Id]));

        Assert.True(publisher.SawPersistedRowsDuringPublish);
        Assert.Equal(2, publisher.PublishedMessages.Count);
        Assert.Equal(MeterCommandStatus.Queued, result.Status);
        Assert.Null(result.ErrorMessage);

        var storedRequest = Assert.Single(db.BulkCommandRequestStore);
        Assert.Equal(MeterCommandStatus.Queued, storedRequest.Status);
        Assert.Equal(2, db.MeterCommandStore.Count);
        Assert.Equal(new[] { meter1Id, meter2Id }.Order(), db.MeterCommandStore.Select(c => c.MeterId).Order());
        Assert.All(db.MeterCommandStore, cmd =>
        {
            Assert.Equal(MeterCommandStatus.Queued, cmd.Status);
            Assert.NotNull(cmd.QueuedAtUtc);
        });
        Assert.Single(db.AuditLogStore);
    }

    [Fact]
    public async Task CreateBulkCommandAsync_WhenBrokerPublishFails_KeepsPersistedPendingRows_AndSetsErrorMessage()
    {
        var zoneId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var meter1Id = Guid.NewGuid();
        var zone = new Zone(zoneId) { Code = "Z01", Name = "Koramangala", Status = ZoneStatus.Active };

        var db = new InMemoryBulkCommandDbContext(
            [zone],
            [new User(adminId) { Name = "Zone Admin", Role = UserRole.ZoneAdmin, Status = UserStatus.Active, ZoneId = zoneId }],
            [new Meter(meter1Id) { Code = "M001", MeterNumber = "MTR-1", ZoneId = zoneId, Zone = zone, Status = MeterStatus.Active }]);

        var publisher = new FailingPublisher();
        var service = new BulkCommandService(
            db,
            new InMemoryExecutor(),
            new TestCurrentUser(true, adminId, "Zone Admin", UserRole.ZoneAdmin, zoneId),
            publisher);

        var result = await service.CreateBulkCommandAsync(
            new CreateBulkCommandRequest(MeterCommandType.RequestLatestReading, [meter1Id]));

        Assert.Equal(MeterCommandStatus.Pending, result.Status);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));

        var storedRequest = Assert.Single(db.BulkCommandRequestStore);
        Assert.Equal(MeterCommandStatus.Pending, storedRequest.Status);
        Assert.Equal(result.ErrorMessage, storedRequest.ErrorMessage);

        var storedCmd = Assert.Single(db.MeterCommandStore);
        Assert.Equal(MeterCommandStatus.Pending, storedCmd.Status);
        Assert.Null(storedCmd.QueuedAtUtc);
    }

    [Fact]
    public async Task CreateBulkCommandAsync_WhenPublisherDisabled_KeepsPersistedPendingRows_WithoutError()
    {
        var zoneId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var meter1Id = Guid.NewGuid();
        var zone = new Zone(zoneId) { Code = "Z01", Name = "Koramangala", Status = ZoneStatus.Active };

        var db = new InMemoryBulkCommandDbContext(
            [zone],
            [new User(adminId) { Name = "Zone Admin", Role = UserRole.ZoneAdmin, Status = UserStatus.Active, ZoneId = zoneId }],
            [new Meter(meter1Id) { Code = "M001", MeterNumber = "MTR-1", ZoneId = zoneId, Zone = zone, Status = MeterStatus.Active }]);

        var publisher = new CapturingPublisher(db, shouldSucceed: false);
        var service = new BulkCommandService(
            db,
            new InMemoryExecutor(),
            new TestCurrentUser(true, adminId, "Zone Admin", UserRole.ZoneAdmin, zoneId),
            publisher);

        var result = await service.CreateBulkCommandAsync(
            new CreateBulkCommandRequest(MeterCommandType.PingMeter, [meter1Id]));

        Assert.Equal(MeterCommandStatus.Pending, result.Status);
        Assert.Null(result.ErrorMessage);
        Assert.Equal(MeterCommandStatus.Pending, Assert.Single(db.MeterCommandStore).Status);
    }

    [Fact]
    public async Task CreateBulkCommandAsync_DoesNotOverwriteWorkerProgressAfterPublish()
    {
        var adminId = Guid.NewGuid();
        var zone = new Zone(Guid.NewGuid());
        var meter1 = new Meter { Zone = zone, ZoneId = zone.Id };
        var meter2 = new Meter { Zone = zone, ZoneId = zone.Id };
        var db = new InMemoryBulkCommandDbContext(
            [zone], [new User(adminId) { Name = "Zone Admin" }], [meter1, meter2]);
        var publisher = new CapturingPublisher(db, shouldSucceed: true)
        {
            OnPublish = () =>
            {
                var batch = Assert.Single(db.BulkCommandRequestStore);
                batch.Status = MeterCommandStatus.Processing;
                batch.SucceededCount = 1;
                db.MeterCommandStore.Single(c => c.MeterId == meter1.Id).Status = MeterCommandStatus.Succeeded;
            }
        };
        var service = new BulkCommandService(
            db, new InMemoryExecutor(), new TestCurrentUser(true, adminId, "Zone Admin", UserRole.ZoneAdmin, zone.Id),
            publisher);

        var result = await service.CreateBulkCommandAsync(
            new CreateBulkCommandRequest(MeterCommandType.PingMeter, [meter1.Id, meter2.Id]));

        Assert.Equal(MeterCommandStatus.Processing, result.Status);
        Assert.Equal(1, result.SucceededCount);
        Assert.Equal(MeterCommandStatus.Succeeded, db.MeterCommandStore.Single(c => c.MeterId == meter1.Id).Status);
        Assert.Equal(MeterCommandStatus.Queued, db.MeterCommandStore.Single(c => c.MeterId == meter2.Id).Status);
    }

    private sealed class CapturingPublisher : IMeterCommandPublisher
    {
        private readonly InMemoryBulkCommandDbContext _db;
        private readonly bool _shouldSucceed;

        public CapturingPublisher(InMemoryBulkCommandDbContext db, bool shouldSucceed)
        {
            _db = db;
            _shouldSucceed = shouldSucceed;
        }

        public bool SawPersistedRowsDuringPublish { get; private set; }
        public List<MeterCommandMessage> PublishedMessages { get; } = [];
        public Action? OnPublish { get; init; }

        public Task<bool> PublishAsync(MeterCommandMessage message, CancellationToken cancellationToken = default) =>
            PublishBatchAsync([message], cancellationToken);

        public Task<bool> PublishBatchAsync(
            IReadOnlyList<MeterCommandMessage> messages,
            CancellationToken cancellationToken = default)
        {
            SawPersistedRowsDuringPublish =
                _db.BulkCommandRequestStore.Count > 0 &&
                _db.MeterCommandStore.Count == messages.Count &&
                _db.SaveCalls > 0;

            PublishedMessages.AddRange(messages);
            OnPublish?.Invoke();
            return Task.FromResult(_shouldSucceed);
        }
    }

    private sealed class FailingPublisher : IMeterCommandPublisher
    {
        public Task<bool> PublishAsync(MeterCommandMessage message, CancellationToken cancellationToken = default) =>
            Task.FromException<bool>(new InvalidOperationException("RabbitMQ broker unreachable."));

        public Task<bool> PublishBatchAsync(
            IReadOnlyList<MeterCommandMessage> messages,
            CancellationToken cancellationToken = default) =>
            Task.FromException<bool>(new InvalidOperationException("RabbitMQ broker unreachable."));
    }

    private sealed class InMemoryBulkCommandDbContext : IApplicationDbContext
    {
        public List<Zone> ZoneStore { get; }
        public List<User> UserStore { get; }
        public List<Meter> MeterStore { get; }
        public List<BulkCommandRequest> BulkCommandRequestStore { get; } = [];
        public List<MeterCommand> MeterCommandStore { get; } = [];
        public List<AuditLog> AuditLogStore { get; } = [];
        public int SaveCalls { get; private set; }

        public InMemoryBulkCommandDbContext(List<Zone> zones, List<User> users, List<Meter> meters)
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

        public void UpdateEntity<TEntity>(TEntity entity) where TEntity : class
        {
        }

        public void RemoveEntity<TEntity>(TEntity entity) where TEntity : class
        {
        }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveCalls++;
            return Task.FromResult(1);
        }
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
}
