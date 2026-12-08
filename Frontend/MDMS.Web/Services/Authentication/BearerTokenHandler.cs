using System.Net;
using System.Net.Http.Headers;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Security.Claims;
using System.Text;
using MDMS.Web.Services.ApiClient;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace MDMS.Web.Services.Authentication;

public sealed class BearerTokenHandler : DelegatingHandler
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> RefreshLocks = new();
    private static readonly ConcurrentDictionary<string, (DateTimeOffset ExpiresAtUtc, AuthRefreshResponse Response)> RecentRotations = new();
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IAuthApiClient _authApiClient;

    public BearerTokenHandler(IHttpContextAccessor httpContextAccessor, IAuthApiClient authApiClient)
    {
        _httpContextAccessor = httpContextAccessor;
        _authApiClient = authApiClient;
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var context = _httpContextAccessor.HttpContext;
        var accessToken = context?.User.FindFirst(AuthSessionClaims.AccessToken)?.Value;
        if (!string.IsNullOrWhiteSpace(accessToken))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        var contentLength = request.Content?.Headers.ContentLength;
        var canReplay = request.Content is null || contentLength is <= 1_048_576;
        var retryCopy = canReplay ? await CloneRequestAsync(request, cancellationToken) : null;
        var response = await base.SendAsync(request, cancellationToken);
        if (context?.User.Identity?.IsAuthenticated != true)
            return response;

        if (response.StatusCode == HttpStatusCode.Forbidden)
        {
            response.Dispose();
            await SignOutAsync(context);
            return new HttpResponseMessage(HttpStatusCode.Unauthorized) { RequestMessage = request };
        }
        if (response.StatusCode != HttpStatusCode.Unauthorized)
            return response;

        var refreshToken = context.User.FindFirst(AuthSessionClaims.RefreshToken)?.Value;
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            response.Dispose();
            await SignOutAsync(context);
            return new HttpResponseMessage(HttpStatusCode.Unauthorized) { RequestMessage = request };
        }

        try
        {
            var refreshed = await RefreshWithCoordinationAsync(refreshToken, cancellationToken);
            var identity = (ClaimsIdentity)context.User.Identity!;
            ReplaceClaim(identity, AuthSessionClaims.AccessToken, refreshed.AccessToken);
            ReplaceClaim(identity, AuthSessionClaims.RefreshToken, refreshed.RefreshToken ?? string.Empty);
            var ticket = await context.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            var properties = ticket.Properties ?? new AuthenticationProperties { IsPersistent = refreshed.IsPersistent };
            properties.ExpiresUtc = refreshed.RefreshExpiresAtUtc;
            await context.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, context.User, properties);

            response.Dispose();
            if (retryCopy is null)
                return new HttpResponseMessage(HttpStatusCode.Unauthorized) { RequestMessage = request };
            retryCopy.Headers.Authorization = new AuthenticationHeaderValue("Bearer", refreshed.AccessToken);
            return await base.SendAsync(retryCopy, cancellationToken);
        }
        catch (Exception exception) when (exception is AuthApiException or HttpRequestException)
        {
            response.Dispose();
            await SignOutAsync(context);
            return new HttpResponseMessage(HttpStatusCode.Unauthorized) { RequestMessage = request };
        }
    }

    private static void ReplaceClaim(ClaimsIdentity identity, string claimType, string value)
    {
        var existing = identity.FindFirst(claimType);
        if (existing is not null) identity.RemoveClaim(existing);
        if (!string.IsNullOrWhiteSpace(value)) identity.AddClaim(new Claim(claimType, value));
    }

    private async Task<AuthRefreshResponse> RefreshWithCoordinationAsync(
        string refreshToken, CancellationToken cancellationToken)
    {
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken)));
        var now = DateTimeOffset.UtcNow;
        if (RecentRotations.TryGetValue(key, out var previous) && previous.ExpiresAtUtc > now)
            return previous.Response;

        var gate = RefreshLocks.GetOrAdd(key, static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);
        try
        {
            now = DateTimeOffset.UtcNow;
            if (RecentRotations.TryGetValue(key, out previous) && previous.ExpiresAtUtc > now)
                return previous.Response;

            var response = await _authApiClient.RefreshAsync(refreshToken, cancellationToken);
            RecentRotations[key] = (now.AddSeconds(20), response);
            foreach (var entry in RecentRotations.Where(entry => entry.Value.ExpiresAtUtc <= now).ToArray())
                RecentRotations.TryRemove(entry.Key, out _);
            return response;
        }
        finally
        {
            gate.Release();
        }
    }

    private static async Task<HttpRequestMessage> CloneRequestAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var clone = new HttpRequestMessage(request.Method, request.RequestUri)
        {
            Version = request.Version,
            VersionPolicy = request.VersionPolicy
        };
        foreach (var header in request.Headers)
            clone.Headers.TryAddWithoutValidation(header.Key, header.Value);
        if (request.Content is not null)
        {
            var bytes = await request.Content.ReadAsByteArrayAsync(cancellationToken);
            clone.Content = new ByteArrayContent(bytes);
            foreach (var header in request.Content.Headers)
                clone.Content.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }
        return clone;
    }

    private static Task SignOutAsync(HttpContext context) =>
        context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
}
