using MDMS.Application.Common.Exceptions;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using MDMS.Application.UseCases.Customers;
using MDMS.Application.UseCases.Zones;
using MDMS.Domain.Common;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;
using MDMS.Infrastructure.Security;

namespace MDMS.Tests.UseCases.Zones;

public sealed class ZoneAndUserServiceTests
{
    [Fact]
    public async Task CreateZoneAsync_CreatesZoneSettingsNewAdminAndSendsCredentials()
    {
        var db = new InMemoryZoneUserDbContext(
            [new Zone(Guid.NewGuid()) { Code = "Z09", Name = "Existing zone" }],
            [new User(Guid.NewGuid()) { Code = "ZA09", Role = UserRole.ZoneAdmin, Email = "existing@example.com" }],
            []);
        var emailService = new CapturingEmailService();
        var currentUser = new TestCurrentUser(true, Guid.NewGuid(), "Enterprise", UserRole.EnterpriseAdmin, null);
        var userService = new UserService(
            db,
            new InMemoryExecutor(),
            currentUser,
            new PasswordHasherService(),
            emailService);
        var zoneService = new ZoneService(
            db,
            new InMemoryExecutor(),
            currentUser,
            userService);

        var created = await zoneService.CreateZoneAsync(new CreateZoneRequest(
            "Mangalore",
            "Coastal Karnataka",
            "575001",
            "Coastal feeder",
            12.9141,
            74.8560,
            AdminId: null,
            AdminName: "Raj Kumar",
            AdminEmail: "raj.zone@mdms.in",
            AdminPhone: "+91-98450-99999"));

        Assert.Equal("Z10", created.Code);
        Assert.Equal("Mangalore", created.Name);
        Assert.NotNull(created.AdminId);
        Assert.Equal("Raj Kumar", created.AdminName);
        Assert.Equal(2, db.ZoneStore.Count);
        Assert.Single(db.ZoneSettingsStore);
        Assert.Equal(2, db.UserStore.Count);
        var createdAdmin = Assert.Single(db.UserStore, user => user.Id == created.AdminId);
        Assert.Equal("ZA10", createdAdmin.Code);
        Assert.Equal(UserRole.ZoneAdmin, createdAdmin.Role);
        Assert.Equal(created.Id, createdAdmin.ZoneId);
        var sent = Assert.Single(emailService.CredentialsSent);
        Assert.Equal("raj.zone@mdms.in", sent.ToEmail);
    }

    [Fact]
    public async Task GetDeactivationImpactAsync_ReturnsExactMeterAndCustomerCounts()
    {
        var zoneId = Guid.NewGuid();
        var db = new InMemoryZoneUserDbContext(
            [new Zone(zoneId) { Code = "Z01", Name = "Koramangala", Status = ZoneStatus.Active }],
            [new User(Guid.NewGuid()) { Role = UserRole.EndUser, ZoneId = zoneId }],
            [
                new Meter(Guid.NewGuid()) { ZoneId = zoneId, Status = MeterStatus.Active },
                new Meter(Guid.NewGuid()) { ZoneId = zoneId, Status = MeterStatus.Deactivated }
            ]);
        var currentUser = new TestCurrentUser(true, Guid.NewGuid(), "Enterprise", UserRole.EnterpriseAdmin, null);
        var userService = new UserService(
            db,
            new InMemoryExecutor(),
            currentUser,
            new PasswordHasherService(),
            new CapturingEmailService());
        var zoneService = new ZoneService(
            db,
            new InMemoryExecutor(),
            currentUser,
            userService);

        var impact = await zoneService.GetDeactivationImpactAsync(zoneId);

        Assert.Equal(2, impact.TotalMeters);
        Assert.Equal(1, impact.ActiveMeters);
        Assert.Equal(1, impact.CustomerCount);
    }

    [Fact]
    public async Task SetUserStatusAsync_PreventsSelfDeactivationAndAuditsOtherUsers()
    {
        var selfId = Guid.NewGuid();
        var otherId = Guid.NewGuid();
        var other = new User(otherId)
        {
            Code = "ZA01",
            Name = "Zone Admin",
            Email = "za01@mdms.in",
            Role = UserRole.ZoneAdmin,
            Status = UserStatus.Active
        };
        var db = new InMemoryZoneUserDbContext([], [other], []);
        var userService = new UserService(
            db,
            new InMemoryExecutor(),
            new TestCurrentUser(true, selfId, "Enterprise", UserRole.EnterpriseAdmin, null),
            new PasswordHasherService(),
            new CapturingEmailService());

        await Assert.ThrowsAsync<DomainValidationException>(() =>
            userService.SetUserStatusAsync(selfId, new SetUserStatusRequest(UserStatus.Deactivated)));

        var updated = await userService.SetUserStatusAsync(otherId, new SetUserStatusRequest(UserStatus.Deactivated));
        Assert.Equal(UserStatus.Deactivated, updated.Status);
        Assert.NotNull(updated.DeactivatedAtUtc);
        var log = Assert.Single(db.AuditLogStore);
        Assert.Equal("DeactivateUser", log.Action);
    }

    private sealed record TestCurrentUser(
        bool IsAuthenticated,
        Guid? UserId,
        string UserName,
        UserRole? Role,
        Guid? ZoneId) : ICurrentUser;

    private sealed class CapturingEmailService : IEmailService
    {
        public List<(string ToEmail, string Password)> CredentialsSent { get; } = [];

        public string BuildPasswordResetUrl(string rawToken) => string.Empty;

        public Task SendCredentialsEmailAsync(
            string toEmail,
            string userName,
            string temporaryPassword,
            CancellationToken cancellationToken = default)
        {
            CredentialsSent.Add((toEmail, temporaryPassword));
            return Task.CompletedTask;
        }

        public Task SendPasswordResetEmailAsync(string toEmail, string userName, string resetUrl, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<PagedResult<MailMessageDto>> GetMailMessagesAsync(string? toEmail = null, int page = 1, int pageSize = 20, CancellationToken cancellationToken = default) =>
            Task.FromResult(new PagedResult<MailMessageDto>([], 0, page, pageSize));

        public Task<MailMessageDto?> MarkMailAsReadAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<MailMessageDto?>(null);

        public Task<bool> DeleteMailMessageAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);
    }

    private sealed class InMemoryZoneUserDbContext(
        List<Zone> zones,
        List<User> users,
        List<Meter> meters) : IApplicationDbContext
    {
        public List<Zone> ZoneStore { get; } = zones;
        public List<User> UserStore { get; } = users;
        public List<Meter> MeterStore { get; } = meters;
        public List<ZoneSettings> ZoneSettingsStore { get; } = [];
        public List<AuditLog> AuditLogStore { get; } = [];

        public IQueryable<User> Users => UserStore.AsQueryable();
        public IQueryable<Zone> Zones => ZoneStore.AsQueryable();
        public IQueryable<Meter> Meters => MeterStore.AsQueryable();
        public IQueryable<MeterReading> MeterReadings => Array.Empty<MeterReading>().AsQueryable();
        public IQueryable<Bill> Bills => Array.Empty<Bill>().AsQueryable();
        public IQueryable<BillDay> BillDays => Array.Empty<BillDay>().AsQueryable();
        public IQueryable<Alert> Alerts => Array.Empty<Alert>().AsQueryable();
        public IQueryable<Notification> Notifications => Array.Empty<Notification>().AsQueryable();
        public IQueryable<AuditLog> AuditLogs => AuditLogStore.AsQueryable();
        public IQueryable<ZoneSettings> ZoneSettings => ZoneSettingsStore.AsQueryable();
        public IQueryable<EnterpriseSettings> EnterpriseSettings => Array.Empty<EnterpriseSettings>().AsQueryable();
        public IQueryable<UserNotificationPreference> UserNotificationPreferences =>
            Array.Empty<UserNotificationPreference>().AsQueryable();
        public IQueryable<PasswordResetToken> PasswordResetTokens => Array.Empty<PasswordResetToken>().AsQueryable();
        public IQueryable<MailMessage> MailMessages => Array.Empty<MailMessage>().AsQueryable();

        public void AddEntity<TEntity>(TEntity entity) where TEntity : class
        {
            if (entity is Zone zone) ZoneStore.Add(zone);
            else if (entity is ZoneSettings zs) ZoneSettingsStore.Add(zs);
            else if (entity is User user) UserStore.Add(user);
            else if (entity is AuditLog log) AuditLogStore.Add(log);
        }

        public void UpdateEntity<TEntity>(TEntity entity) where TEntity : class { }
        public void RemoveEntity<TEntity>(TEntity entity) where TEntity : class { }
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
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
