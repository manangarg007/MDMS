namespace MDMS.Web.Services.ApiClient;

public interface IAuthApiClient
{
    Task<AuthLoginResponse> LoginAsync(AuthLoginRequest request, CancellationToken cancellationToken = default);
    Task<AuthRefreshResponse> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default);
    Task RevokeRefreshTokenAsync(string refreshToken, CancellationToken cancellationToken = default);
    Task<string> RequestPasswordResetAsync(string email, CancellationToken cancellationToken = default);
    Task<AuthResetTokenValidation> ValidateResetTokenAsync(string token, CancellationToken cancellationToken = default);
    Task ResetPasswordAsync(string token, string newPassword, CancellationToken cancellationToken = default);
    Task SetupPasswordAsync(string token, string newPassword, CancellationToken cancellationToken = default);
}

public sealed record AuthLoginRequest(string Email, string Password, bool RememberMe = false);

public sealed record AuthLoginResponse(
    string AccessToken,
    DateTimeOffset ExpiresAtUtc,
    AuthUserResponse User,
    string? RefreshToken = null,
    DateTimeOffset? RefreshExpiresAtUtc = null,
    bool IsPersistent = false);

public sealed record AuthRefreshResponse(
    string AccessToken,
    DateTimeOffset ExpiresAtUtc,
    string? RefreshToken,
    DateTimeOffset RefreshExpiresAtUtc,
    bool IsPersistent);

public sealed record AuthUserResponse(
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

public sealed record AuthResetTokenValidation(bool Valid, string? Reason);

public sealed class AuthApiException : Exception
{
    public AuthApiException(
        int statusCode,
        string message,
        IReadOnlyDictionary<string, string[]>? fieldErrors = null)
        : base(message)
    {
        StatusCode = statusCode;
        FieldErrors = fieldErrors ?? new Dictionary<string, string[]>();
    }

    public int StatusCode { get; }
    public IReadOnlyDictionary<string, string[]> FieldErrors { get; }
}
