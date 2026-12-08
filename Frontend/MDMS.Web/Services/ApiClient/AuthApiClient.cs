using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.Web.Services.ApiClient;

public sealed class AuthApiClient : IAuthApiClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _httpClient;
    private readonly ILogger<AuthApiClient> _logger;

    public AuthApiClient(HttpClient httpClient, ILogger<AuthApiClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<AuthLoginResponse> LoginAsync(
        AuthLoginRequest request,
        CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.PostAsJsonAsync(
            "/api/auth/login",
            request,
            JsonOptions,
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw await CreateExceptionAsync("login", response, cancellationToken);
        }

        var result = await response.Content.ReadFromJsonAsync<AuthLoginResponse>(JsonOptions, cancellationToken);
        if (result is null || string.IsNullOrWhiteSpace(result.AccessToken))
        {
            _logger.LogWarning("POST {Operation} returned an empty authentication response.", "Login");
            throw new AuthApiException((int)response.StatusCode, "The authentication service returned an invalid response.");
        }

        return result;
    }

    public async Task<AuthRefreshResponse> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.PostAsJsonAsync("/api/auth/refresh", new { refreshToken }, JsonOptions, cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw await CreateExceptionAsync("refresh session", response, cancellationToken);
        var result = await response.Content.ReadFromJsonAsync<AuthRefreshResponse>(JsonOptions, cancellationToken);
        return result ?? throw new AuthApiException((int)response.StatusCode, "The authentication service returned an invalid refresh response.");
    }

    public async Task RevokeRefreshTokenAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.PostAsJsonAsync("/api/auth/logout", new { refreshToken }, JsonOptions, cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw await CreateExceptionAsync("revoke session", response, cancellationToken);
    }

    public async Task<string> RequestPasswordResetAsync(
        string email,
        CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.PostAsJsonAsync(
            "/api/auth/forgot-password",
            new ForgotPasswordApiRequest(email),
            JsonOptions,
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw await CreateExceptionAsync("forgot password", response, cancellationToken);
        }

        var result = await response.Content.ReadFromJsonAsync<ForgotPasswordApiResponse>(JsonOptions, cancellationToken);
        return result?.Message ?? "If an account with that email exists, a password reset link has been sent.";
    }

    public async Task<AuthResetTokenValidation> ValidateResetTokenAsync(
        string token,
        CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.GetAsync(
            $"/api/auth/reset-password/{Uri.EscapeDataString(token)}/validate",
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw await CreateExceptionAsync("validate reset token", response, cancellationToken);
        }

        var result = await response.Content.ReadFromJsonAsync<AuthResetTokenValidation>(JsonOptions, cancellationToken);
        return result ?? new AuthResetTokenValidation(false, "not-found");
    }

    public async Task ResetPasswordAsync(
        string token,
        string newPassword,
        CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.PostAsJsonAsync(
            "/api/auth/reset-password",
            new ResetPasswordApiRequest(token, newPassword),
            JsonOptions,
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw await CreateExceptionAsync("reset password", response, cancellationToken);
        }
    }

    public async Task SetupPasswordAsync(
        string token,
        string newPassword,
        CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.PostAsJsonAsync(
            "/api/auth/setup-password",
            new SetupPasswordApiRequest(token, newPassword),
            JsonOptions,
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw await CreateExceptionAsync("setup password", response, cancellationToken);
        }
    }

    private async Task<AuthApiException> CreateExceptionAsync(
        string operation,
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        var problem = await response.Content.ReadFromJsonAsync<AuthProblemDetails>(JsonOptions, cancellationToken);
        var detail = problem?.Detail ?? problem?.Title ?? "The authentication request could not be completed.";
        _logger.LogWarning("Authentication API {Operation} returned HTTP {StatusCode}.", operation, (int)response.StatusCode);

        return new AuthApiException((int)response.StatusCode, detail, problem?.Errors);
    }

    private sealed record ForgotPasswordApiRequest(string Email);
    private sealed record ForgotPasswordApiResponse(string Message);
    private sealed record ResetPasswordApiRequest(string Token, string NewPassword);
    private sealed record SetupPasswordApiRequest(string Token, string NewPassword);

    private sealed class AuthProblemDetails : ProblemDetails
    {
        public Dictionary<string, string[]>? Errors { get; init; }
    }
}
