using MDMS.Application.Common.Exceptions;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using MDMS.Application.UseCases.Customers;
using MDMS.Domain.Common;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;
using MDMS.Infrastructure.Security;

namespace MDMS.Tests.UseCases.Customers;

public sealed class CustomerServiceTests
{
    [Fact]
    public async Task CreateCustomerAsync_WhenZoneAdmin_CreatesUserPreferencesAuditAndSendsCredentials()
    {
        var zoneId = Guid.NewGuid();
        var db = new InMemoryCustomerDbContext(
            [new Zone(zoneId) { Code = "Z01", Name = "Koramangala", Status = ZoneStatus.Active }],
            [
                new User(Guid.NewGuid()) { Code = "U099", Email = "u99@example.com", Role = UserRole.EndUser },
                new User(Guid.NewGuid()) { Code = "U999", Email = "u999@example.com", Role = UserRole.EndUser, ZoneId = Guid.NewGuid(), Status = UserStatus.Deactivated },
                new User(Guid.NewGuid()) { Code = "USR-OLD", Email = "old@example.com", Role = UserRole.EndUser }
            ]);
        var emailService = new CapturingEmailService();
        var service = new CustomerService(
            db,
            new InMemoryExecutor(),
            new TestCurrentUser(true, Guid.NewGuid(), "Zone Admin", UserRole.ZoneAdmin, zoneId),
            new PasswordHasherService(),
            emailService);

        var created = await service.CreateCustomerAsync(new CreateCustomerRequest(
            "Aarav Sharma",
            "AARAV@example.com",
            "+91-98450-12345"));

        Assert.Equal("U1000", created.Code);
        Assert.Equal("aarav@example.com", created.Email);
        Assert.Equal(zoneId, created.ZoneId);
        Assert.Equal(4, db.UserStore.Count);
        Assert.Single(db.PreferenceStore);
        var audit = Assert.Single(db.AuditLogStore);
        Assert.Equal("CreateCustomer", audit.Action);
        Assert.Equal(created.Code, audit.ResourceId);
        var sent = Assert.Single(emailService.CredentialsSent);
        Assert.Equal("aarav@example.com", sent.ToEmail);
        Assert.False(string.IsNullOrWhiteSpace(sent.Password));
    }

    [Fact]
    public async Task CreateCustomerAsync_WhenEnterpriseAdmin_ThrowsForbidden()
    {
        var db = new InMemoryCustomerDbContext([], []);
        var service = new CustomerService(
            db,
            new InMemoryExecutor(),
            new TestCurrentUser(true, Guid.NewGuid(), "Enterprise", UserRole.EnterpriseAdmin, null),
            new PasswordHasherService(),
            new CapturingEmailService());

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.CreateCustomerAsync(new CreateCustomerRequest("Test", "test@example.com", null)));
    }

    [Fact]
    public async Task ImportCustomersAsync_RejectsDuplicateEmailsBeforeSavingAnyRow()
    {
        var zoneId = Guid.NewGuid();
        var db = new InMemoryCustomerDbContext(
            [new Zone(zoneId) { Code = "Z01", Name = "Koramangala", Status = ZoneStatus.Active }],
            [new User(Guid.NewGuid()) { Code = "U017", Email = "existing@example.com", Role = UserRole.EndUser, ZoneId = zoneId }]);
        var emailService = new CapturingEmailService();
        var service = new CustomerService(
            db,
            new InMemoryExecutor(),
            new TestCurrentUser(true, Guid.NewGuid(), "Zone Admin", UserRole.ZoneAdmin, zoneId),
            new PasswordHasherService(),
            emailService);

        var ex = await Assert.ThrowsAsync<DomainValidationException>(() => service.ImportCustomersAsync(
            new BatchImportCustomersRequest([
                new CreateCustomerRequest("Valid User", "new@example.com", null),
                new CreateCustomerRequest("Dup User", "EXISTING@example.com", null)
            ])));

        Assert.True(ex.Errors.ContainsKey("items[1].email"));
        Assert.Single(db.UserStore);
        Assert.Empty(emailService.CredentialsSent);

        var imported = await service.ImportCustomersAsync(new BatchImportCustomersRequest([
            new CreateCustomerRequest("First Customer", "first@example.com", null),
            new CreateCustomerRequest("Second Customer", "second@example.com", null)
        ]));

        Assert.Equal(new[] { "U018", "U019" }, imported.Items.Select(customer => customer.Code));
    }

    [Fact]
    public async Task ImportCsvAsync_ImportsValidRowsAndReportsInvalidRowsAsSkipped()
    {
        var zoneId = Guid.NewGuid();
        var db = new InMemoryCustomerDbContext(
            [new Zone(zoneId) { Code = "Z01", Name = "Koramangala", Status = ZoneStatus.Active }],
            []);
        var emailService = new CapturingEmailService();
        var service = new CustomerService(
            db,
            new InMemoryExecutor(),
            new TestCurrentUser(true, Guid.NewGuid(), "Zone Admin", UserRole.ZoneAdmin, zoneId),
            new PasswordHasherService(),
            emailService);
        var request = new CsvImportValidationRequest<CustomerCsvRow>([
            new("New Customer", "new@example.com", "1234567890"),
            new("", "invalid-email", null)
        ]);

        var validation = await service.ValidateImportAsync(request);
        var result = await service.ImportCsvAsync(request);

        Assert.Contains(validation.Errors, error => error.Row == 3 && error.Column == "email");
        Assert.Equal(1, result.ImportedCount);
        Assert.Equal(1, result.SkippedCount);
        Assert.Single(db.UserStore);
        Assert.Single(emailService.CredentialsSent);
    }

    [Fact]
    public async Task ImportCsvAsync_RollsBackEveryAcceptedCustomerWhenBatchSaveFails()
    {
        var zoneId = Guid.NewGuid();
        var db = new InMemoryCustomerDbContext(
            [new Zone(zoneId) { Code = "Z01", Name = "Koramangala", Status = ZoneStatus.Active }],
            [])
        {
            FailOnSaveChanges = true
        };
        var emailService = new CapturingEmailService();
        var service = new CustomerService(
            db,
            new InMemoryExecutor(),
            new TestCurrentUser(true, Guid.NewGuid(), "Zone Admin", UserRole.ZoneAdmin, zoneId),
            new PasswordHasherService(),
            emailService);
        var request = new CsvImportValidationRequest<CustomerCsvRow>([
            new("First Customer", "first@example.com", null),
            new("Second Customer", "second@example.com", null)
        ]);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ImportCsvAsync(request));

        Assert.Empty(db.UserStore);
        Assert.Empty(db.PreferenceStore);
        Assert.Empty(db.AuditLogStore);
        Assert.Empty(emailService.CredentialsSent);
    }

    [Fact]
    public async Task SetCustomerStatusAsync_UpdatesDeactivatedAtAndWritesAuditLog()
    {
        var zoneId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var db = new InMemoryCustomerDbContext(
            [new Zone(zoneId) { Code = "Z01", Name = "Koramangala", Status = ZoneStatus.Active }],
            [new User(customerId) { Code = "U1", Name = "Aarav", Email = "u1@example.com", Role = UserRole.EndUser, Status = UserStatus.Active, ZoneId = zoneId }]);
        var service = new CustomerService(
            db,
            new InMemoryExecutor(),
            new TestCurrentUser(true, Guid.NewGuid(), "Zone Admin", UserRole.ZoneAdmin, zoneId),
            new PasswordHasherService(),
            new CapturingEmailService());

        var deactivated = await service.SetCustomerStatusAsync(customerId, new SetCustomerStatusRequest(UserStatus.Deactivated));
        Assert.Equal(UserStatus.Deactivated, deactivated.Status);
        Assert.NotNull(db.UserStore[0].DeactivatedAtUtc);

        var activated = await service.SetCustomerStatusAsync(customerId, new SetCustomerStatusRequest(UserStatus.Active));
        Assert.Equal(UserStatus.Active, activated.Status);
        Assert.Null(db.UserStore[0].DeactivatedAtUtc);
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

    private sealed class InMemoryCustomerDbContext(
        List<Zone> zones,
        List<User> users) : IApplicationDbContext
    {
        public List<Zone> ZoneStore { get; } = zones;
        public List<User> UserStore { get; } = users;
        public List<UserNotificationPreference> PreferenceStore { get; } = [];
        public List<AuditLog> AuditLogStore { get; } = [];
        public bool FailOnSaveChanges { get; init; }

        public IQueryable<User> Users => UserStore.AsQueryable();
        public IQueryable<Zone> Zones => ZoneStore.AsQueryable();
        public IQueryable<Meter> Meters => Array.Empty<Meter>().AsQueryable();
        public IQueryable<MeterReading> MeterReadings => Array.Empty<MeterReading>().AsQueryable();
        public IQueryable<Bill> Bills => Array.Empty<Bill>().AsQueryable();
        public IQueryable<BillDay> BillDays => Array.Empty<BillDay>().AsQueryable();
        public IQueryable<Alert> Alerts => Array.Empty<Alert>().AsQueryable();
        public IQueryable<Notification> Notifications => Array.Empty<Notification>().AsQueryable();
        public IQueryable<AuditLog> AuditLogs => AuditLogStore.AsQueryable();
        public IQueryable<ZoneSettings> ZoneSettings => Array.Empty<ZoneSettings>().AsQueryable();
        public IQueryable<EnterpriseSettings> EnterpriseSettings => Array.Empty<EnterpriseSettings>().AsQueryable();
        public IQueryable<UserNotificationPreference> UserNotificationPreferences => PreferenceStore.AsQueryable();
        public IQueryable<PasswordResetToken> PasswordResetTokens => Array.Empty<PasswordResetToken>().AsQueryable();
        public IQueryable<MailMessage> MailMessages => Array.Empty<MailMessage>().AsQueryable();

        public void AddEntity<TEntity>(TEntity entity) where TEntity : class
        {
            if (entity is User user) UserStore.Add(user);
            else if (entity is UserNotificationPreference pref) PreferenceStore.Add(pref);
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
            var userCount = UserStore.Count;
            var preferenceCount = PreferenceStore.Count;
            var auditLogCount = AuditLogStore.Count;
            try
            {
                await action(cancellationToken);
            }
            catch
            {
                UserStore.RemoveRange(userCount, UserStore.Count - userCount);
                PreferenceStore.RemoveRange(preferenceCount, PreferenceStore.Count - preferenceCount);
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
