using MDMS.Application.Common.Exceptions;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.DTOs;
using MDMS.Application.UseCases.Meters;
using MDMS.Domain.Common;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;

namespace MDMS.Tests.UseCases.Meters;

public sealed class MeterServiceTests
{
    [Fact]
    public async Task CreateMeterAsync_WhenZoneAdmin_AssignsCallerZoneAndWritesAuditLog()
    {
        var zoneId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var db = new InMemoryMeterDbContext(
            [new Zone(zoneId) { Code = "Z01", Name = "Koramangala", Status = ZoneStatus.Active }],
            [new User(ownerId) { Name = "Aarav", Role = UserRole.EndUser, Status = UserStatus.Active, ZoneId = zoneId }],
            []);

        var service = new MeterService(
            db,
            new InMemoryExecutor(),
            new TestCurrentUser(true, adminId, "Zone Admin", UserRole.ZoneAdmin, zoneId));

        var created = await service.CreateMeterAsync(new CreateMeterRequest(
            "MTR-1001",
            ownerId,
            ZoneId: null,
            "12 MG Road",
            new DateOnly(2026, 12, 1),
            TariffCategory.Residential,
            10.5m));

        Assert.Equal("M001", created.Code);
        Assert.Equal("MTR-1001", created.MeterNumber);
        Assert.Equal(zoneId, created.ZoneId);
        Assert.Single(db.MeterStore);
        var audit = Assert.Single(db.AuditLogStore);
        Assert.Equal("CreateMeter", audit.Action);
        Assert.Equal(created.Code, audit.ResourceId);
        Assert.Equal(adminId, audit.UserId);
    }

    [Fact]
    public async Task CreateMeterAsync_WhenZoneAdminRequestsDifferentZone_ThrowsForbidden()
    {
        var ownZoneId = Guid.NewGuid();
        var otherZoneId = Guid.NewGuid();
        var db = new InMemoryMeterDbContext([], [], []);
        var service = new MeterService(
            db,
            new InMemoryExecutor(),
            new TestCurrentUser(true, Guid.NewGuid(), "Zone Admin", UserRole.ZoneAdmin, ownZoneId));

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => service.CreateMeterAsync(
            new CreateMeterRequest("MTR-1002", Guid.NewGuid(), otherZoneId, "Address", new DateOnly(2026, 12, 1))));
    }

    [Fact]
    public async Task CreateMeterAsync_WhenOwnerInDifferentZone_ThrowsFieldValidationError()
    {
        var zoneA = Guid.NewGuid();
        var zoneB = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var db = new InMemoryMeterDbContext(
            [new Zone(zoneA) { Code = "Z01", Name = "Zone A", Status = ZoneStatus.Active }],
            [new User(ownerId) { Name = "Customer", Role = UserRole.EndUser, Status = UserStatus.Active, ZoneId = zoneB }],
            []);
        var service = new MeterService(
            db,
            new InMemoryExecutor(),
            new TestCurrentUser(true, Guid.NewGuid(), "Enterprise", UserRole.EnterpriseAdmin, null));

        var ex = await Assert.ThrowsAsync<DomainValidationException>(() => service.CreateMeterAsync(
            new CreateMeterRequest("MTR-1003", ownerId, zoneA, "Address", new DateOnly(2026, 12, 1))));

        Assert.True(ex.Errors.ContainsKey("ownerId"));
    }

    [Fact]
    public async Task CreateMeterAsync_WhenDuplicateMeterNumber_ThrowsFieldValidationError()
    {
        var zoneId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var db = new InMemoryMeterDbContext(
            [new Zone(zoneId) { Code = "Z01", Name = "Zone A", Status = ZoneStatus.Active }],
            [new User(ownerId) { Name = "Customer", Role = UserRole.EndUser, Status = UserStatus.Active, ZoneId = zoneId }],
            [new Meter(Guid.NewGuid()) { Code = "M1", MeterNumber = "MTR-DUP", OwnerId = ownerId, ZoneId = zoneId }]);
        var service = new MeterService(
            db,
            new InMemoryExecutor(),
            new TestCurrentUser(true, Guid.NewGuid(), "Zone Admin", UserRole.ZoneAdmin, zoneId));

        var ex = await Assert.ThrowsAsync<DomainValidationException>(() => service.CreateMeterAsync(
            new CreateMeterRequest("mtr-dup", ownerId, zoneId, "Address", new DateOnly(2026, 12, 1))));

        Assert.True(ex.Errors.ContainsKey("meterNumber"));
    }

    [Fact]
    public async Task SetMeterStatusAsync_UpdatesStatusAndWritesAuditLog()
    {
        var zoneId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var meterId = Guid.NewGuid();
        var meter = new Meter(meterId) { Code = "M1", MeterNumber = "MTR-200", OwnerId = ownerId, ZoneId = zoneId, Status = MeterStatus.Active };
        var db = new InMemoryMeterDbContext(
            [new Zone(zoneId) { Code = "Z01", Name = "Zone A", Status = ZoneStatus.Active }],
            [new User(ownerId) { Name = "Customer", Role = UserRole.EndUser, Status = UserStatus.Active, ZoneId = zoneId }],
            [meter]);
        var service = new MeterService(
            db,
            new InMemoryExecutor(),
            new TestCurrentUser(true, Guid.NewGuid(), "Zone Admin", UserRole.ZoneAdmin, zoneId));

        var updated = await service.SetMeterStatusAsync(meterId, new SetMeterStatusRequest(MeterStatus.Deactivated, meter.ConcurrencyToken));

        Assert.Equal(MeterStatus.Deactivated, updated.Status);
        var audit = Assert.Single(db.AuditLogStore);
        Assert.Equal("DeactivateMeter", audit.Action);
    }

    [Fact]
    public async Task BulkDeactivateAsync_DeactivatesZoneMetersAndBlocksCrossZone()
    {
        var zoneA = Guid.NewGuid();
        var zoneB = Guid.NewGuid();
        var m1 = new Meter(Guid.NewGuid()) { Code = "M1", MeterNumber = "MTR-1", ZoneId = zoneA, Status = MeterStatus.Active };
        var m2 = new Meter(Guid.NewGuid()) { Code = "M2", MeterNumber = "MTR-2", ZoneId = zoneA, Status = MeterStatus.Active };
        var inactive = new Meter(Guid.NewGuid()) { Code = "M4", MeterNumber = "MTR-4", ZoneId = zoneA, Status = MeterStatus.Deactivated };
        var mOther = new Meter(Guid.NewGuid()) { Code = "M3", MeterNumber = "MTR-3", ZoneId = zoneB, Status = MeterStatus.Active };
        var db = new InMemoryMeterDbContext([], [], [m1, m2, mOther, inactive]);
        var service = new MeterService(
            db,
            new InMemoryExecutor(),
            new TestCurrentUser(true, Guid.NewGuid(), "Zone Admin", UserRole.ZoneAdmin, zoneA));

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.BulkDeactivateAsync(new BulkDeactivateMetersRequest([m1.Id, mOther.Id])));

        Assert.Equal(MeterStatus.Active, m1.Status);
        Assert.Empty(db.AuditLogs);

        var request = new BulkDeactivateMetersRequest([m1.Id, m2.Id, inactive.Id, m1.Id]);
        var result = await service.BulkDeactivateAsync(request);
        Assert.Equal(2, result.UpdatedCount);
        Assert.Equal(2, result.DeactivatedCount);
        Assert.Equal(1, result.SkippedCount);
        Assert.Equal(MeterStatus.Deactivated, m1.Status);
        Assert.Equal(MeterStatus.Deactivated, m2.Status);
        Assert.Equal(MeterStatus.Active, mOther.Status);
        Assert.Equal(new[] { "M1", "M2" }, db.AuditLogs.OrderBy(log => log.ResourceId).Select(log => log.ResourceId));
        Assert.All(db.AuditLogs, log => Assert.Equal("DeactivateMeter", log.Action));

        var retry = await service.BulkDeactivateAsync(request);
        Assert.Equal(0, retry.DeactivatedCount);
        Assert.Equal(3, retry.SkippedCount);
        Assert.Equal(2, db.AuditLogs.Count());
    }

    [Fact]
    public async Task ImportMetersAsync_ValidatesAllRowsBeforeSaving()
    {
        var zoneId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var db = new InMemoryMeterDbContext(
            [new Zone(zoneId) { Code = "Z01", Name = "Zone A", Status = ZoneStatus.Active }],
            [new User(ownerId) { Name = "Customer", Role = UserRole.EndUser, Status = UserStatus.Active, ZoneId = zoneId }],
            []);
        var service = new MeterService(
            db,
            new InMemoryExecutor(),
            new TestCurrentUser(true, Guid.NewGuid(), "Zone Admin", UserRole.ZoneAdmin, zoneId));

        var invalidBatch = new BatchImportMetersRequest([
            new CreateMeterRequest("MTR-OK", ownerId, zoneId, "Addr 1", new DateOnly(2026, 12, 1)),
            new CreateMeterRequest("MTR-OK", ownerId, zoneId, "Addr 2", new DateOnly(2026, 12, 1))
        ]);

        var ex = await Assert.ThrowsAsync<DomainValidationException>(() => service.ImportMetersAsync(invalidBatch));
        Assert.True(ex.Errors.ContainsKey("items[1].meterNumber"));
        Assert.Empty(db.MeterStore);

        var validBatch = new BatchImportMetersRequest([
            new CreateMeterRequest("MTR-A", ownerId, zoneId, "Addr 1", new DateOnly(2026, 12, 1)),
            new CreateMeterRequest("MTR-B", ownerId, zoneId, "Addr 2", new DateOnly(2026, 12, 1))
        ]);

        var imported = await service.ImportMetersAsync(validBatch);
        Assert.Equal(2, imported.ImportedCount);
        Assert.Equal(new[] { "M001", "M002" }, imported.Items.Select(meter => meter.Code));
        Assert.Equal(2, db.MeterStore.Count);
    }

    [Fact]
    public async Task ImportCsvAsync_ImportsValidRowsAndReportsInvalidRowsAsSkipped()
    {
        var zoneId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var db = new InMemoryMeterDbContext(
            [new Zone(zoneId) { Code = "Z01", Name = "Zone A", Status = ZoneStatus.Active }],
            [new User(ownerId) { Name = "Customer", Role = UserRole.EndUser, Status = UserStatus.Active, ZoneId = zoneId }],
            []);
        var service = new MeterService(
            db,
            new InMemoryExecutor(),
            new TestCurrentUser(true, Guid.NewGuid(), "Zone Admin", UserRole.ZoneAdmin, zoneId));
        var request = new CsvImportValidationRequest<MeterCsvRow>([
            new("MTR-CSV-1", ownerId.ToString(), "10 Main Street", "2026-12-01", "Residential", "12.5", "Active"),
            new("", ownerId.ToString(), "", "not-a-date", "Invalid", "bad", "Invalid")
        ]);

        var validation = await service.ValidateImportAsync(request);
        var result = await service.ImportCsvAsync(request);

        Assert.Contains(validation.Errors, error => error.Row == 3 && error.Column == "meterNumber");
        Assert.Equal(1, result.ImportedCount);
        Assert.Equal(1, result.SkippedCount);
        Assert.Single(db.MeterStore);
    }

    [Fact]
    public async Task ImportCsvAsync_RollsBackEveryAcceptedMeterWhenBatchSaveFails()
    {
        var zoneId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var db = new InMemoryMeterDbContext(
            [new Zone(zoneId) { Code = "Z01", Name = "Zone A", Status = ZoneStatus.Active }],
            [new User(ownerId) { Name = "Customer", Role = UserRole.EndUser, Status = UserStatus.Active, ZoneId = zoneId }],
            [])
        {
            FailOnSaveChanges = true
        };
        var service = new MeterService(
            db,
            new InMemoryExecutor(),
            new TestCurrentUser(true, Guid.NewGuid(), "Zone Admin", UserRole.ZoneAdmin, zoneId));
        var request = new CsvImportValidationRequest<MeterCsvRow>([
            new("MTR-CSV-1", ownerId.ToString(), "10 Main Street", "2026-12-01", "Residential", "12.5", "Active"),
            new("MTR-CSV-2", ownerId.ToString(), "11 Main Street", "2026-12-01", "Residential", "14.5", "Active")
        ]);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ImportCsvAsync(request));

        Assert.Empty(db.MeterStore);
        Assert.Empty(db.AuditLogStore);
    }

    private sealed record TestCurrentUser(
        bool IsAuthenticated,
        Guid? UserId,
        string UserName,
        UserRole? Role,
        Guid? ZoneId) : ICurrentUser;

    private sealed class InMemoryMeterDbContext(
        List<Zone> zones,
        List<User> users,
        List<Meter> meters) : IApplicationDbContext
    {
        public List<Zone> ZoneStore { get; } = zones;
        public List<User> UserStore { get; } = users;
        public List<Meter> MeterStore { get; } = meters;
        public List<AuditLog> AuditLogStore { get; } = [];
        public bool FailOnSaveChanges { get; init; }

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
        public IQueryable<UserNotificationPreference> UserNotificationPreferences =>
            Array.Empty<UserNotificationPreference>().AsQueryable();
        public IQueryable<PasswordResetToken> PasswordResetTokens => Array.Empty<PasswordResetToken>().AsQueryable();
        public IQueryable<MailMessage> MailMessages => Array.Empty<MailMessage>().AsQueryable();

        public void AddEntity<TEntity>(TEntity entity) where TEntity : class
        {
            if (entity is Meter meter) MeterStore.Add(meter);
            else if (entity is AuditLog log) AuditLogStore.Add(log);
        }

        public void UpdateEntity<TEntity>(TEntity entity) where TEntity : class { }
        public void RemoveEntity<TEntity>(TEntity entity) where TEntity : class { }
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            if (FailOnSaveChanges) throw new InvalidOperationException("Injected transaction failure.");
            return Task.FromResult(1);
        }

        public async Task ExecuteInTransactionAsync(
            Func<CancellationToken, Task> action,
            CancellationToken cancellationToken = default)
        {
            var meterCount = MeterStore.Count;
            var auditLogCount = AuditLogStore.Count;
            try
            {
                await action(cancellationToken);
            }
            catch
            {
                MeterStore.RemoveRange(meterCount, MeterStore.Count - meterCount);
                AuditLogStore.RemoveRange(auditLogCount, AuditLogStore.Count - auditLogCount);
                throw;
            }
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
