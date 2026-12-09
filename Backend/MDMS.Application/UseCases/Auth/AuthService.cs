using System.Security.Cryptography;
using System.Text;
using MDMS.Application.Common.Exceptions;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Security;
using MDMS.Application.DTOs;
using MDMS.Domain.Common;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;

namespace MDMS.Application.UseCases.Auth;

public sealed class AuthService : IAuthService
{
    private static readonly TimeSpan ResetTokenLifetime = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan RefreshTokenLifetime = TimeSpan.FromDays(30);
    private const string GenericForgotPasswordMessage =
        "If an account with that email exists, a password reset link has been sent.";

    private readonly IApplicationDbContext _db;
    private readonly IPasswordResetTokenRedemption _resetTokenRedemption;
    private readonly IAsyncQueryableExecutor _executor;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtTokenGenerator _jwtTokenGenerator;
    private readonly IEmailService _emailService;
    private readonly IAccountSetupService _accountSetup;

    public AuthService(
        IApplicationDbContext db,
        IPasswordResetTokenRedemption resetTokenRedemption,
        IAsyncQueryableExecutor executor,
        IPasswordHasher passwordHasher,
        IJwtTokenGenerator jwtTokenGenerator,
        IEmailService emailService,
        IAccountSetupService accountSetup)
    {
        _db = db;
        _resetTokenRedemption = resetTokenRedemption;
        _executor = executor;
        _passwordHasher = passwordHasher;
        _jwtTokenGenerator = jwtTokenGenerator;
        _emailService = emailService;
        _accountSetup = accountSetup;
    }

    public async Task<LoginResponseDto> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = NormalizeEmail(request.Email);
        if (string.IsNullOrEmpty(normalizedEmail) || string.IsNullOrEmpty(request.Password))
        {
            throw new DomainValidationException("Email and password are required.");
        }

        var user = await _executor.FirstOrDefaultAsync(
            _db.Users.Where(u => u.Email.ToLower() == normalizedEmail),
            cancellationToken);

        if (user is null)
        {
            await RecordAuthAuditAsync(
                userId: null,
                userName: normalizedEmail,
                action: "Login",
                resourceId: null,
                status: AuditLogStatus.Failed,
                details: "Failed login attempt: unknown email.",
                cancellationToken: cancellationToken);

            throw new AuthFailureException(
                AuthFailureReason.UnknownEmail,
                "unknown-email",
                401,
                "No account was found with that email address.");
        }

        if (user.Status == UserStatus.Deactivated)
        {
            await RecordAuthAuditAsync(
                userId: user.Id,
                userName: user.Name,
                action: "Login",
                resourceId: user.Code,
                status: AuditLogStatus.Failed,
                details: $"Blocked login attempt for deactivated account {user.Code}.",
                cancellationToken: cancellationToken);

            throw new AuthFailureException(
                AuthFailureReason.AccountDeactivated,
                "deactivated",
                403,
                "This account is deactivated. Contact your administrator.");
        }

        if (!await _passwordHasher.VerifyLoginAsync(user, request.Password, cancellationToken))
        {
            await RecordAuthAuditAsync(
                userId: user.Id,
                userName: user.Name,
                action: "Login",
                resourceId: user.Code,
                status: AuditLogStatus.Failed,
                details: $"Failed login attempt for {user.Code}: invalid password.",
                cancellationToken: cancellationToken);

            throw new AuthFailureException(
                AuthFailureReason.WrongPassword,
                "wrong-password",
                401,
                "The password you entered is incorrect.");
        }

        var token = _jwtTokenGenerator.GenerateToken(user);
        var now = DateTimeOffset.UtcNow;
        var refreshToken = CreateRefreshToken(user.Id, Guid.NewGuid(), now, request.RememberMe);
        _db.AddEntity(refreshToken.Record);
        _db.AddEntity(CreateAuthAuditLog(
            user.Id,
            user.Name,
            "Login",
            user.Code,
            AuditLogStatus.Success,
            $"User {user.Name} ({user.Code}) signed in.",
            now));
        await _db.SaveChangesAsync(cancellationToken);
        var userDto = await MapUserDtoAsync(user, cancellationToken);
        return new LoginResponseDto(token.AccessToken, token.ExpiresAtUtc, userDto,
            refreshToken.RawToken, refreshToken.Record.ExpiresAtUtc, request.RememberMe);
    }

    public async Task<RefreshTokenResponseDto> RefreshAsync(
        string refreshToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken)) throw InvalidRefreshToken();
        var tokenHash = HashResetToken(refreshToken.Trim());
        var storedToken = await _executor.FirstOrDefaultAsync(
            _db.RefreshTokens.Where(token => token.TokenHash == tokenHash), cancellationToken);
        if (storedToken is null) throw InvalidRefreshToken();

        var now = DateTimeOffset.UtcNow;
        var rejected = false;
        RefreshTokenResponseDto? result = null;
        await _db.ExecuteInTransactionAsync(async ct =>
        {
            if (storedToken.RevokedAtUtc.HasValue)
            {
                await _db.RevokeRefreshTokenFamilyAsync(storedToken.FamilyId, now, ct);
                rejected = true;
                return;
            }

            var user = await _executor.FirstOrDefaultAsync(
                _db.Users.Where(candidate => candidate.Id == storedToken.UserId), ct);
            if (storedToken.ExpiresAtUtc <= now)
            {
                await _db.TryRevokeRefreshTokenAsync(tokenHash, now, ct);
                rejected = true;
                return;
            }

            if (user is null || user.Status != UserStatus.Active)
            {
                await _db.RevokeUserRefreshTokensAsync(storedToken.UserId, now, ct);
                rejected = true;
                return;
            }

            if (!await _db.TryRevokeRefreshTokenAsync(tokenHash, now, ct))
            {
                await _db.RevokeRefreshTokenFamilyAsync(storedToken.FamilyId, now, ct);
                rejected = true;
                return;
            }

            var replacement = CreateRefreshToken(user.Id, storedToken.FamilyId, now, storedToken.IsPersistent);
            _db.AddEntity(replacement.Record);
            await _db.SaveChangesAsync(ct);
            var accessToken = _jwtTokenGenerator.GenerateToken(user);
            result = new RefreshTokenResponseDto(accessToken.AccessToken, accessToken.ExpiresAtUtc,
                replacement.RawToken, replacement.Record.ExpiresAtUtc, storedToken.IsPersistent);
        }, cancellationToken);

        if (rejected || result is null) throw InvalidRefreshToken();
        return result;
    }

    public async Task RevokeRefreshTokenAsync(
        string refreshToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken)) return;
        var tokenHash = HashResetToken(refreshToken.Trim());
        var storedToken = await _executor.FirstOrDefaultAsync(
            _db.RefreshTokens.Where(token => token.TokenHash == tokenHash), cancellationToken);
        if (storedToken is null) return;
        var user = await _executor.FirstOrDefaultAsync(
            _db.Users.Where(u => u.Id == storedToken.UserId), cancellationToken);
        var now = DateTimeOffset.UtcNow;
        await _db.ExecuteInTransactionAsync(async ct =>
        {
            await _db.RevokeRefreshTokenFamilyAsync(storedToken.FamilyId, now, ct);
            _db.AddEntity(CreateAuthAuditLog(
                storedToken.UserId,
                user?.Name ?? storedToken.UserId.ToString(),
                "Logout",
                user?.Code ?? storedToken.UserId.ToString(),
                AuditLogStatus.Success,
                $"User {user?.Name ?? storedToken.UserId.ToString()} signed out.",
                now));
            await _db.SaveChangesAsync(ct);
        }, cancellationToken);
    }

    private async Task RecordAuthAuditAsync(
        Guid? userId,
        string userName,
        string action,
        string? resourceId,
        AuditLogStatus status,
        string details,
        CancellationToken cancellationToken)
    {
        _db.AddEntity(CreateAuthAuditLog(userId, userName, action, resourceId, status, details, DateTimeOffset.UtcNow));
        await _db.SaveChangesAsync(cancellationToken);
    }

    private static AuditLog CreateAuthAuditLog(
        Guid? userId,
        string userName,
        string action,
        string? resourceId,
        AuditLogStatus status,
        string details,
        DateTimeOffset timestampUtc) =>
        new(Guid.NewGuid())
        {
            TimestampUtc = timestampUtc,
            UserId = userId,
            UserName = string.IsNullOrWhiteSpace(userName) ? "System" : userName,
            Action = action,
            Resource = "Auth",
            ResourceId = resourceId,
            Status = status,
            Details = details
        };

    private static (string RawToken, RefreshToken Record) CreateRefreshToken(
        Guid userId, Guid familyId, DateTimeOffset now, bool isPersistent)
    {
        var rawToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var record = new RefreshToken
        {
            UserId = userId,
            FamilyId = familyId,
            IsPersistent = isPersistent,
            TokenHash = HashResetToken(rawToken),
            ExpiresAtUtc = now.Add(RefreshTokenLifetime)
        };
        return (rawToken, record);
    }

    private static AuthFailureException InvalidRefreshToken() => new(
        AuthFailureReason.TokenExpired, "invalid-refresh-token", 401,
        "The refresh session is invalid or expired. Sign in again.");

    public async Task<ForgotPasswordResponseDto> ForgotPasswordAsync(
        ForgotPasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = NormalizeEmail(request.Email);
        if (string.IsNullOrEmpty(normalizedEmail))
        {
            throw new DomainValidationException("Email address is required.");
        }

        var user = await _executor.FirstOrDefaultAsync(
            _db.Users.Where(u => u.Email.ToLower() == normalizedEmail),
            cancellationToken);

        if (user is { Status: UserStatus.Active, PasswordHash.Length: 0 })
        {
            await _accountSetup.SendSetupLinkAsync(user.Id, cancellationToken);
        }
        else if (user is { Status: UserStatus.Active })
        {
            var rawToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();
            var tokenHash = HashResetToken(rawToken);
            var now = DateTimeOffset.UtcNow;

            var resetToken = new PasswordResetToken(Guid.NewGuid(), now)
            {
                UserId = user.Id,
                TokenHash = tokenHash,
                ExpiresAtUtc = now.Add(ResetTokenLifetime)
            };

            _db.AddEntity(resetToken);
            await _db.SaveChangesAsync(cancellationToken);

            var resetUrl = _emailService.BuildPasswordResetUrl(rawToken);
            await _emailService.SendPasswordResetEmailAsync(
                user.Email,
                user.Name,
                resetUrl,
                cancellationToken);
        }

        return new ForgotPasswordResponseDto(GenericForgotPasswordMessage);
    }

    public async Task<ValidateResetTokenResponseDto> ValidateResetTokenAsync(
        string token,
        CancellationToken cancellationToken = default)
    {
        var record = await FindResetTokenAsync(token, cancellationToken);
        if (record is null)
        {
            return new ValidateResetTokenResponseDto(false, "not-found");
        }

        if (record.IsUsed)
        {
            return new ValidateResetTokenResponseDto(false, "used");
        }

        if (record.IsExpired(DateTimeOffset.UtcNow))
        {
            return new ValidateResetTokenResponseDto(false, "expired");
        }

        return new ValidateResetTokenResponseDto(true, null);
    }

    public async Task ResetPasswordAsync(
        ResetPasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        PasswordPolicy.EnsureValid(request.NewPassword);

        var record = await FindResetTokenAsync(request.Token, cancellationToken);
        if (record is null)
        {
            throw new AuthFailureException(
                AuthFailureReason.TokenNotFound,
                "not-found",
                400,
                "This password reset link is invalid.");
        }

        if (record.IsUsed)
        {
            throw new AuthFailureException(
                AuthFailureReason.TokenUsed,
                "used",
                400,
                "This password reset link has already been used.");
        }

        var now = DateTimeOffset.UtcNow;
        if (record.IsExpired(now))
        {
            throw new AuthFailureException(
                AuthFailureReason.TokenExpired,
                "expired",
                400,
                "This password reset link has expired.");
        }

        var user = await _executor.FirstOrDefaultAsync(
            _db.Users.Where(u => u.Id == record.UserId),
            cancellationToken);

        if (user is null || user.PasswordHash.Length == 0)
        {
            throw new AuthFailureException(
                AuthFailureReason.TokenNotFound,
                "not-found",
                400,
                "This password reset link is invalid.");
        }

        if (user.Status == UserStatus.Deactivated)
        {
            throw new AuthFailureException(
                AuthFailureReason.AccountDeactivated,
                "deactivated",
                403,
                "This account is deactivated. Contact your administrator.");
        }

        var newPasswordHash = _passwordHasher.HashPassword(request.NewPassword);
        var tokenRedeemed = false;
        await _db.ExecuteInTransactionAsync(async transactionCancellationToken =>
        {
            tokenRedeemed = await _resetTokenRedemption.TryMarkUsedAsync(
                record.TokenHash,
                now,
                transactionCancellationToken);
            if (!tokenRedeemed)
            {
                return;
            }

            _db.UpdateEntity(user);
            user.PasswordHash = newPasswordHash;
            await _db.RevokeUserRefreshTokensAsync(user.Id, now, transactionCancellationToken);
            await _db.SaveChangesAsync(transactionCancellationToken);
        }, cancellationToken);

        if (!tokenRedeemed)
        {
            throw new AuthFailureException(
                AuthFailureReason.TokenUsed,
                "used",
                400,
                "This password reset link has already been used.");
        }
    }

    public async Task ChangePasswordAsync(
        Guid userId,
        ChangePasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(request.CurrentPassword))
        {
            throw new DomainValidationException("Current password is required.");
        }

        PasswordPolicy.EnsureValid(request.NewPassword);

        var user = await _executor.FirstOrDefaultAsync(
            _db.Users.Where(u => u.Id == userId),
            cancellationToken);

        if (user is null)
        {
            throw new AuthFailureException(
                AuthFailureReason.UnknownEmail,
                "unknown-user",
                404,
                "User account was not found.");
        }

        if (user.Status == UserStatus.Deactivated)
        {
            throw new AuthFailureException(
                AuthFailureReason.AccountDeactivated,
                "deactivated",
                403,
                "This account is deactivated. Contact your administrator.");
        }

        if (!_passwordHasher.VerifyPassword(request.CurrentPassword, user.PasswordHash))
        {
            throw new AuthFailureException(
                AuthFailureReason.InvalidCurrentPassword,
                "invalid-current-password",
                400,
                "Current password is incorrect.");
        }

        await _db.ExecuteInTransactionAsync(async ct =>
        {
            _db.UpdateEntity(user);
            user.PasswordHash = _passwordHasher.HashPassword(request.NewPassword);
            await _db.RevokeUserRefreshTokensAsync(user.Id, DateTimeOffset.UtcNow, ct);
            await _db.SaveChangesAsync(ct);
        }, cancellationToken);
    }

    public async Task<AuthUserDto?> GetCurrentUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await _executor.FirstOrDefaultAsync(
            _db.Users.Where(u => u.Id == userId),
            cancellationToken);

        return user is null ? null : await MapUserDtoAsync(user, cancellationToken);
    }

    private async Task<PasswordResetToken?> FindResetTokenAsync(
        string rawToken,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return null;
        }

        var tokenHash = HashResetToken(rawToken.Trim());
        return await _executor.FirstOrDefaultAsync(
            _db.PasswordResetTokens.Where(t => t.TokenHash == tokenHash),
            cancellationToken);
    }

    private async Task<AuthUserDto> MapUserDtoAsync(User user, CancellationToken cancellationToken)
    {
        string? zoneName = null;
        if (user.ZoneId.HasValue)
        {
            var zoneId = user.ZoneId.Value;
            zoneName = await _executor.FirstOrDefaultAsync(
                _db.Zones.Where(z => z.Id == zoneId).Select(z => z.Name),
                cancellationToken);
        }

        return new AuthUserDto(
            user.Id,
            user.Code,
            user.Name,
            user.Email,
            user.Phone,
            user.Role.ToString(),
            user.Status.ToString(),
            user.ZoneId,
            zoneName,
            user.CreatedAtUtc);
    }

    public static string HashResetToken(string rawToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static string NormalizeEmail(string? email) =>
        email?.Trim().ToLowerInvariant() ?? string.Empty;
}
