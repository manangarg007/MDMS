namespace MDMS.Application.DTOs;

public sealed record LoginRequest(string Email, string Password, bool RememberMe = false);

public sealed record AuthUserDto(
    Guid Id,
    string Code,
    string Name,
    string Email,
    string? Phone,
    string Role,
    string Status,
    Guid? ZoneId,
    string? ZoneName,
    DateTimeOffset CreatedAtUtc);

public sealed record LoginResponseDto(
    string AccessToken,
    DateTimeOffset ExpiresAtUtc,
    AuthUserDto User,
    string? RefreshToken = null,
    DateTimeOffset? RefreshExpiresAtUtc = null,
    bool IsPersistent = false);

public sealed record RefreshTokenRequest(string? RefreshToken = null);
public sealed record RefreshTokenResponseDto(
    string AccessToken,
    DateTimeOffset ExpiresAtUtc,
    string? RefreshToken,
    DateTimeOffset RefreshExpiresAtUtc,
    bool IsPersistent);

public sealed record ForgotPasswordRequest(string Email);

public sealed record ForgotPasswordResponseDto(string Message);

public sealed record ValidateResetTokenResponseDto(bool Valid, string? Reason);

public sealed record ResetPasswordRequest(string Token, string NewPassword);

public sealed record SetupPasswordRequest(string Token, string NewPassword);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record MailMessageDto(
    Guid Id,
    string ToEmail,
    string Subject,
    string Body,
    string Type,
    string? ResetUrl,
    DateTimeOffset SentAtUtc,
    bool IsRead);
