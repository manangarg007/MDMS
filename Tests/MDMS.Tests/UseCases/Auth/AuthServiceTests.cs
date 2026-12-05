using System.Threading;
using MDMS.Application.Common.Exceptions;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using MDMS.Application.UseCases.Auth;
using MDMS.Domain.Common;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;
using MDMS.Infrastructure.Security;

namespace MDMS.Tests.UseCases.Auth;

public sealed class AuthServiceTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LoginAsync_WithValidCredentials_ReturnsTokenAndUser(bool legacyHash)
    {
        var zoneId = Guid.NewGuid();
        var password = "Password@123";
        var hasher = new PasswordHasherService();
        var user = new User(Guid.NewGuid())
        {
            Code = "ZA01",
            Name = "Zone Admin",
            Email = "zone.z01@mdms.in",
            PasswordHash = legacyHash ? Pbkdf2PasswordHasher.HashPassword(password, "seed-ZA01")
                : hasher.HashPassword(password),
            Role = UserRole.ZoneAdmin,
            Status = UserStatus.Active,
            ZoneId = zoneId
        };
        var zone = new Zone(zoneId) { Code = "Z01", Name = "Koramangala" };

        var db = new InMemoryAuthDbContext([user], [zone]);
        var service = CreateService(db, hasher, out _);
        var originalHash = user.PasswordHash;

        var result = await service.LoginAsync(new LoginRequest("  ZONE.Z01@mdms.in ", password));

        Assert.Equal("jwt-token", result.AccessToken);
        Assert.Equal("ZoneAdmin", result.User.Role);
        Assert.Equal("Koramangala", result.User.ZoneName);
        Assert.Equal(zoneId, result.User.ZoneId);
        Assert.Equal(legacyHash, originalHash != user.PasswordHash);
        Assert.True(hasher.VerifyPassword(password, user.PasswordHash));
        Assert.False(Pbkdf2PasswordHasher.VerifyPassword(password, user.PasswordHash));
    }

    [Fact]
    public async Task LoginAsync_WithUnknownEmail_ThrowsUnknownEmail()
    {
        var db = new InMemoryAuthDbContext([], []);
        var service = CreateService(db, new PasswordHasherService(), out _);

        var ex = await Assert.ThrowsAsync<AuthFailureException>(
            () => service.LoginAsync(new LoginRequest("missing@mdms.in", "Password@123")));

        Assert.Equal(AuthFailureReason.UnknownEmail, ex.Reason);
        Assert.Equal(401, ex.StatusCode);
    }

    [Fact]
    public async Task LoginAsync_WithDeactivatedUser_ThrowsAccountDeactivated()
    {
        var hasher = new PasswordHasherService();
        var user = new User(Guid.NewGuid())
        {
            Code = "U012",
            Email = "u012@customers.mdms.in",
            PasswordHash = hasher.HashPassword("Password@123"),
            Role = UserRole.EndUser,
            Status = UserStatus.Deactivated
        };
        var db = new InMemoryAuthDbContext([user], []);
        var service = CreateService(db, hasher, out _);

        var ex = await Assert.ThrowsAsync<AuthFailureException>(
            () => service.LoginAsync(new LoginRequest("u012@customers.mdms.in", "Password@123")));

        Assert.Equal(AuthFailureReason.AccountDeactivated, ex.Reason);
        Assert.Equal(403, ex.StatusCode);
    }

    [Fact]
    public async Task LoginAsync_WithWrongPassword_ThrowsWrongPassword()
    {
        var hasher = new PasswordHasherService();
        var user = new User(Guid.NewGuid())
        {
            Code = "U001",
            Email = "u001@customers.mdms.in",
            PasswordHash = Pbkdf2PasswordHasher.HashPassword("Password@123", "seed-U001"),
            Role = UserRole.EndUser,
            Status = UserStatus.Active
        };
        var db = new InMemoryAuthDbContext([user], []);
        var service = CreateService(db, hasher, out _);
        var originalHash = user.PasswordHash;

        var ex = await Assert.ThrowsAsync<AuthFailureException>(
            () => service.LoginAsync(new LoginRequest("u001@customers.mdms.in", "WrongPass@123")));

        Assert.Equal(AuthFailureReason.WrongPassword, ex.Reason);
        Assert.Equal(401, ex.StatusCode);
        Assert.Equal(originalHash, user.PasswordHash);
    }

    [Fact]
    public async Task ForgotAndResetPassword_EndToEnd_AllowsSingleUseAndRejectsReuse()
    {
        var hasher = new PasswordHasherService();
        var user = new User(Guid.NewGuid())
        {
            Code = "U001",
            Name = "Aarav",
            Email = "u001@customers.mdms.in",
            PasswordHash = hasher.HashPassword("OldPass@123"),
            Role = UserRole.EndUser,
            Status = UserStatus.Active
        };
        var db = new InMemoryAuthDbContext([user], []);
        var service = CreateService(db, hasher, out var fakeEmail);

        await service.ForgotPasswordAsync(new ForgotPasswordRequest("unknown@mdms.in"));
        Assert.Empty(db.TokenStore);
        Assert.Empty(fakeEmail.ResetUrls);

        var response = await service.ForgotPasswordAsync(new ForgotPasswordRequest(user.Email));
        Assert.False(string.IsNullOrWhiteSpace(response.Message));
        var resetUrl = Assert.Single(fakeEmail.ResetUrls);
        var rawToken = resetUrl.Split('/').Last();

        var validation = await service.ValidateResetTokenAsync(rawToken);
        Assert.True(validation.Valid);

        await service.ResetPasswordAsync(new ResetPasswordRequest(rawToken, "NewPass@123"));
        Assert.True(hasher.VerifyPassword("NewPass@123", user.PasswordHash));

        var reuseValidation = await service.ValidateResetTokenAsync(rawToken);
        Assert.False(reuseValidation.Valid);
        Assert.Equal("used", reuseValidation.Reason);

        var reuseEx = await Assert.ThrowsAsync<AuthFailureException>(
            () => service.ResetPasswordAsync(new ResetPasswordRequest(rawToken, "AnotherPass@123")));
        Assert.Equal(AuthFailureReason.TokenUsed, reuseEx.Reason);
    }

    [Fact]
    public async Task ResetPasswordAsync_WhenRedeemedConcurrently_OnlyOneRequestSucceeds()
    {
        using var redemptionBarrier = new Barrier(2);
        var hasher = new PasswordHasherService();
        var user = new User(Guid.NewGuid())
        {
            Code = "U001",
            Email = "u001@customers.mdms.in",
            PasswordHash = hasher.HashPassword("OldPass@123"),
            Role = UserRole.EndUser,
            Status = UserStatus.Active
        };
        var rawToken = "parallel-reset-token";
        var resetToken = new PasswordResetToken(Guid.NewGuid())
        {
            UserId = user.Id,
            TokenHash = AuthService.HashResetToken(rawToken),
            ExpiresAtUtc = DateTimeOffset.UtcNow.AddMinutes(10)
        };
        var db = new InMemoryAuthDbContext([user], [], [resetToken], redemptionBarrier);
        var service = CreateService(db, hasher, out _);

        async Task<AuthFailureException?> RedeemAsync(string password)
        {
            try
            {
                await service.ResetPasswordAsync(new ResetPasswordRequest(rawToken, password));
                return null;
            }
            catch (AuthFailureException exception)
            {
                return exception;
            }
        }

        var results = await Task.WhenAll(
            Task.Run(() => RedeemAsync("FirstPass@123")),
            Task.Run(() => RedeemAsync("SecondPass@123")));

        Assert.Single(results, result => result is null);
        var loser = Assert.IsType<AuthFailureException>(Assert.Single(results, result => result is not null));
        Assert.Equal(AuthFailureReason.TokenUsed, loser.Reason);
        Assert.Equal("This password reset link has already been used.", loser.Message);
        Assert.True(
            hasher.VerifyPassword("FirstPass@123", user.PasswordHash)
            || hasher.VerifyPassword("SecondPass@123", user.PasswordHash));
    }

    [Fact]
    public async Task ValidateResetTokenAsync_WhenExpired_ReturnsExpired()
    {
        var rawToken = "expired-token-sample";
        var expiredRecord = new PasswordResetToken(Guid.NewGuid())
        {
            UserId = Guid.NewGuid(),
            TokenHash = AuthService.HashResetToken(rawToken),
            ExpiresAtUtc = DateTimeOffset.UtcNow.AddMinutes(-1)
        };
        var db = new InMemoryAuthDbContext([], [], [expiredRecord]);
        var service = CreateService(db, new PasswordHasherService(), out _);

        var result = await service.ValidateResetTokenAsync(rawToken);

        Assert.False(result.Valid);
        Assert.Equal("expired", result.Reason);
    }

    [Fact]
    public async Task ChangePasswordAsync_VerifiesCurrentPasswordAndEnforcesPolicy()
    {
        var hasher = new PasswordHasherService();
        var user = new User(Guid.NewGuid())
        {
            Code = "E01",
            Email = "enterprise.admin@mdms.in",
            PasswordHash = hasher.HashPassword("Current@123"),
            Role = UserRole.EnterpriseAdmin,
            Status = UserStatus.Active
        };
        var db = new InMemoryAuthDbContext([user], []);
        var service = CreateService(db, hasher, out _);

        await Assert.ThrowsAsync<AuthFailureException>(
            () => service.ChangePasswordAsync(user.Id, new ChangePasswordRequest("Wrong@123", "NewPass@123")));

        await Assert.ThrowsAsync<DomainValidationException>(
            () => service.ChangePasswordAsync(user.Id, new ChangePasswordRequest("Current@123", "weak")));

        await service.ChangePasswordAsync(user.Id, new ChangePasswordRequest("Current@123", "Updated@123"));
        Assert.True(hasher.VerifyPassword("Updated@123", user.PasswordHash));
    }

    [Fact]
    public async Task ForgotPassword_ForPendingAccount_SendsSetupLinkInsteadOfResetToken()
    {
        var user = new User(Guid.NewGuid()) { Email = "pending@example.test", Role = UserRole.EndUser };
        var db = new InMemoryAuthDbContext([user], []);
        var setup = new RecordingAccountSetup();
        var service = CreateService(db, new PasswordHasherService(), out var email, setup);

        var response = await service.ForgotPasswordAsync(new ForgotPasswordRequest(user.Email));
        var unknown = await service.ForgotPasswordAsync(new ForgotPasswordRequest("unknown@example.test"));

        Assert.Equal(unknown.Message, response.Message);
        Assert.Equal(user.Id, Assert.Single(setup.InvitedUsers));
        Assert.Empty(email.ResetUrls);
        Assert.Empty(db.TokenStore);
    }

    private static AuthService CreateService(
        InMemoryAuthDbContext db,
        IPasswordHasher hasher,
        out FakeEmailService fakeEmail,
        IAccountSetupService? accountSetup = null)
    {
        fakeEmail = new FakeEmailService();
        return new AuthService(db, db, new InMemoryExecutor(), hasher, new FakeJwtGenerator(), fakeEmail,
            accountSetup ?? new RecordingAccountSetup());
    }

    private sealed class FakeJwtGenerator : IJwtTokenGenerator
    {
        public GeneratedTokenDto GenerateToken(User user) =>
            new("jwt-token", DateTimeOffset.UtcNow.AddHours(1));
    }

    private sealed class FakeEmailService : IEmailService
    {
        public List<string> ResetUrls { get; } = [];

        public string BuildPasswordResetUrl(string rawToken) =>
            $"http://localhost:5173/reset-password/{rawToken}";

        public Task SendAccountSetupEmailAsync(
            string toEmail,
            string userName,
            string setupToken,
            CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SendPasswordResetEmailAsync(
            string toEmail,
            string userName,
            string resetUrl,
            CancellationToken cancellationToken = default)
        {
            ResetUrls.Add(resetUrl);
            return Task.CompletedTask;
        }

        public Task<PagedResult<MailMessageDto>> GetMailMessagesAsync(
            string? toEmail = null,
            int page = 1,
            int pageSize = 20,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new PagedResult<MailMessageDto>([], 0, page, pageSize));

        public Task<MailMessageDto?> MarkMailAsReadAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<MailMessageDto?>(null);

        public Task<bool> DeleteMailMessageAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);
    }

    internal sealed class InMemoryAuthDbContext : IApplicationDbContext, IPasswordResetTokenRedemption
    {
        private readonly object _tokenLock = new();
        private readonly Barrier? _redemptionBarrier;

        public List<User> UserStore { get; }
        public List<Zone> ZoneStore { get; }
        public List<PasswordResetToken> TokenStore { get; }
        public List<MailMessage> MailStore { get; } = [];

        public InMemoryAuthDbContext(
            List<User> users,
            List<Zone> zones,
            List<PasswordResetToken>? tokens = null,
            Barrier? redemptionBarrier = null)
        {
            UserStore = users;
            ZoneStore = zones;
            TokenStore = tokens ?? [];
            _redemptionBarrier = redemptionBarrier;
        }

        public IQueryable<User> Users => UserStore.AsQueryable();
        public IQueryable<Zone> Zones => ZoneStore.AsQueryable();
        public IQueryable<Meter> Meters => Array.Empty<Meter>().AsQueryable();
        public IQueryable<MeterReading> MeterReadings => Array.Empty<MeterReading>().AsQueryable();
        public IQueryable<Bill> Bills => Array.Empty<Bill>().AsQueryable();
        public IQueryable<BillDay> BillDays => Array.Empty<BillDay>().AsQueryable();
        public IQueryable<Alert> Alerts => Array.Empty<Alert>().AsQueryable();
        public IQueryable<Notification> Notifications => Array.Empty<Notification>().AsQueryable();
        public IQueryable<AuditLog> AuditLogs => Array.Empty<AuditLog>().AsQueryable();
        public IQueryable<ZoneSettings> ZoneSettings => Array.Empty<ZoneSettings>().AsQueryable();
        public IQueryable<EnterpriseSettings> EnterpriseSettings => Array.Empty<EnterpriseSettings>().AsQueryable();
        public IQueryable<UserNotificationPreference> UserNotificationPreferences =>
            Array.Empty<UserNotificationPreference>().AsQueryable();
        public IQueryable<PasswordResetToken> PasswordResetTokens => TokenStore.AsQueryable();
        public IQueryable<MailMessage> MailMessages => MailStore.AsQueryable();

        public void AddEntity<TEntity>(TEntity entity) where TEntity : class
        {
            if (entity is PasswordResetToken token) TokenStore.Add(token);
            else if (entity is User user) UserStore.Add(user);
            else if (entity is MailMessage mail) MailStore.Add(mail);
        }

        public void UpdateEntity<TEntity>(TEntity entity) where TEntity : class { }
        public void RemoveEntity<TEntity>(TEntity entity) where TEntity : class { }
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);

        public async Task<bool> TryMarkUsedAsync(
            string tokenHash,
            DateTimeOffset usedAtUtc,
            CancellationToken cancellationToken = default)
        {
            if (_redemptionBarrier is not null)
            {
                await Task.Run(() => _redemptionBarrier.SignalAndWait(cancellationToken), cancellationToken);
            }

            lock (_tokenLock)
            {
                var token = TokenStore.FirstOrDefault(candidate => candidate.TokenHash == tokenHash);
                if (token is null || token.IsUsed)
                {
                    return false;
                }

                token.UsedAtUtc = usedAtUtc;
                return true;
            }
        }
    }

    internal sealed class InMemoryExecutor : IAsyncQueryableExecutor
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
