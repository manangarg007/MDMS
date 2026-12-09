using MDMS.Application.Common.Exceptions;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using MDMS.Application.UseCases.AuditLogs;
using MDMS.Application.UseCases.Auth;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;

namespace MDMS.Tests.UseCases.AuditLogs;

public sealed class AuditLogCoverageTests
{
    [Fact]
    public async Task LoginAndLogout_WriteAuditEntriesWithoutSecrets()
    {
        var userId = Guid.NewGuid();
        var user = new User(userId)
        {
            Code = "E01",
            Name = "Enterprise Admin",
            Email = "enterprise.admin@mdms.in",
            Role = UserRole.EnterpriseAdmin,
            Status = UserStatus.Active,
            PasswordHash = "hashed"
        };

        var db = new InMemoryAuditDbContext([user]);
        var authService = new AuthService(
            db,
            db,
            new InMemoryExecutor(),
            new StubPasswordHasher(valid: true),
            new StubJwtGenerator(),
            new StubEmailService(),
            new StubAccountSetupService());

        var login = await authService.LoginAsync(new LoginRequest("enterprise.admin@mdms.in", "SecretPass123!", false));
        Assert.Equal("E01", login.User.Code);

        await authService.RevokeRefreshTokenAsync(login.RefreshToken);

        Assert.Equal(2, db.AuditLogStore.Count);
        var loginAudit = db.AuditLogStore[0];
        Assert.Equal("Login", loginAudit.Action);
        Assert.Equal("Auth", loginAudit.Resource);
        Assert.Equal(AuditLogStatus.Success, loginAudit.Status);
        Assert.Equal("Enterprise Admin", loginAudit.UserName);
        Assert.DoesNotContain("SecretPass123!", loginAudit.Details ?? string.Empty);

        var logoutAudit = db.AuditLogStore[1];
        Assert.Equal("Logout", logoutAudit.Action);
        Assert.Equal("Auth", logoutAudit.Resource);
        Assert.Equal(AuditLogStatus.Success, logoutAudit.Status);
        Assert.DoesNotContain(login.RefreshToken, logoutAudit.Details ?? string.Empty);
    }

    [Fact]
    public async Task LoginWithWrongPassword_WritesFailedAuditEntry()
    {
        var user = new User(Guid.NewGuid())
        {
            Code = "Z01",
            Name = "Zone Admin",
            Email = "zone.z01@mdms.in",
            Role = UserRole.ZoneAdmin,
            Status = UserStatus.Active,
            PasswordHash = "hashed"
        };

        var db = new InMemoryAuditDbContext([user]);
        var authService = new AuthService(
            db,
            db,
            new InMemoryExecutor(),
            new StubPasswordHasher(valid: false),
            new StubJwtGenerator(),
            new StubEmailService(),
            new StubAccountSetupService());

        await Assert.ThrowsAsync<AuthFailureException>(() =>
            authService.LoginAsync(new LoginRequest("zone.z01@mdms.in", "WrongPass!", false)));

        var audit = Assert.Single(db.AuditLogStore);
        Assert.Equal("Login", audit.Action);
        Assert.Equal(AuditLogStatus.Failed, audit.Status);
        Assert.Equal("Zone Admin", audit.UserName);
        Assert.DoesNotContain("WrongPass!", audit.Details ?? string.Empty);
    }

    [Fact]
    public async Task GetAuditLogsAsync_ResolvesUserNameFromNavigationWhenAvailable()
    {
        var user = new User(Guid.NewGuid()) { Name = "Riya Sharma", Code = "ZA01" };
        var db = new InMemoryAuditDbContext([user]);
        db.AuditLogStore.Add(new AuditLog(Guid.NewGuid())
        {
            Code = "LOG0001",
            UserId = user.Id,
            User = user,
            UserName = user.Id.ToString(),
            Action = "GenerateBill",
            Resource = "Bill",
            ResourceId = "B0001",
            Status = AuditLogStatus.Success,
            Details = "Generated bill B0001"
        });

        var readService = new AuditLogReadService(db, new InMemoryExecutor());
        var page = await readService.GetAuditLogsAsync(new AuditLogQueryParams());

        var dto = Assert.Single(page.Items);
        Assert.Equal("Riya Sharma", dto.UserName);
        Assert.Equal("B0001", dto.ResourceId);
    }

    private sealed class InMemoryAuditDbContext : IApplicationDbContext, IPasswordResetTokenRedemption
    {
        public List<User> UserStore { get; }
        public List<RefreshToken> RefreshTokenStore { get; } = [];
        public List<AuditLog> AuditLogStore { get; } = [];

        public InMemoryAuditDbContext(List<User> users) => UserStore = users;

        public IQueryable<User> Users => UserStore.AsQueryable();
        public IQueryable<Zone> Zones => Array.Empty<Zone>().AsQueryable();
        public IQueryable<Meter> Meters => Array.Empty<Meter>().AsQueryable();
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
        public IQueryable<RefreshToken> RefreshTokens => RefreshTokenStore.AsQueryable();
        public IQueryable<MailMessage> MailMessages => Array.Empty<MailMessage>().AsQueryable();

        public void AddEntity<TEntity>(TEntity entity) where TEntity : class
        {
            switch (entity)
            {
                case RefreshToken token:
                    RefreshTokenStore.Add(token);
                    break;
                case AuditLog log:
                    AuditLogStore.Add(log);
                    break;
            }
        }

        public void UpdateEntity<TEntity>(TEntity entity) where TEntity : class { }
        public void RemoveEntity<TEntity>(TEntity entity) where TEntity : class { }
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);

        public Task<bool> TryMarkUsedAsync(string tokenHash, DateTimeOffset usedAtUtc, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task RevokeRefreshTokenFamilyAsync(Guid familyId, DateTimeOffset revokedAtUtc, CancellationToken cancellationToken = default)
        {
            foreach (var token in RefreshTokenStore.Where(t => t.FamilyId == familyId && t.RevokedAtUtc is null))
            {
                token.RevokedAtUtc = revokedAtUtc;
            }
            return Task.CompletedTask;
        }
    }

    private sealed class InMemoryExecutor : IAsyncQueryableExecutor
    {
        public Task<int> CountAsync<T>(IQueryable<T> query, CancellationToken cancellationToken = default) => Task.FromResult(query.Count());
        public Task<T?> FirstOrDefaultAsync<T>(IQueryable<T> query, CancellationToken cancellationToken = default) => Task.FromResult(query.FirstOrDefault());
        public Task<List<T>> ToListAsync<T>(IQueryable<T> query, CancellationToken cancellationToken = default) => Task.FromResult(query.ToList());
        public Task<bool> AnyAsync<T>(IQueryable<T> query, CancellationToken cancellationToken = default) => Task.FromResult(query.Any());
    }

    private sealed class StubPasswordHasher(bool valid) : IPasswordHasher
    {
        public string HashPassword(string password) => "hashed";
        public bool VerifyPassword(string password, string passwordHash) => valid;
        public Task<bool> VerifyLoginAsync(User user, string password, CancellationToken cancellationToken = default) => Task.FromResult(valid);
    }

    private sealed class StubJwtGenerator : IJwtTokenGenerator
    {
        public GeneratedTokenDto GenerateToken(User user) =>
            new("jwt-token", DateTimeOffset.UtcNow.AddMinutes(10));
    }

    private sealed class StubEmailService : IEmailService
    {
        public string BuildPasswordResetUrl(string rawToken) => $"https://example/reset#{rawToken}";
        public Task SendAccountSetupEmailAsync(string toEmail, string userName, string setupToken, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SendPasswordResetEmailAsync(string toEmail, string userName, string resetUrl, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<PagedResult<MailMessageDto>> GetMailMessagesAsync(string? toEmail = null, int page = 1, int pageSize = 20, CancellationToken cancellationToken = default) =>
            Task.FromResult(new PagedResult<MailMessageDto>([], 0, page, pageSize));
        public Task<MailMessageDto?> MarkMailAsReadAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<MailMessageDto?>(null);
        public Task<bool> DeleteMailMessageAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(false);
    }

    private sealed class StubAccountSetupService : IAccountSetupService
    {
        public Task SendSetupLinkAsync(Guid userId, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<bool> CompleteAsync(string token, string newPassword, CancellationToken cancellationToken = default) => Task.FromResult(true);
    }
}
