using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using MDMS.API.Controllers;
using MDMS.API.Security;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;
using MDMS.Infrastructure.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace MDMS.Tests.Controllers;

public sealed class JwtAccessTests : IAsyncLifetime
{
    private const string ProtectedRoute = "/test/protected";
    private const string EnterpriseDashboard = "/api/dashboard/enterprise";
    private readonly JwtOptions _jwt = new()
    {
        SecretKey = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N")
    };
    private readonly User _account = new(Guid.NewGuid()) { Role = UserRole.EndUser, ZoneId = Guid.NewGuid() };
    private readonly QueryExecutor _executor = new();
    private AccountDatabase _database = null!;
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _database = new AccountDatabase(_account);
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddProblemDetails();
        builder.Services.AddAccountJwtAuthentication(_jwt.SecretKey, _jwt.Issuer, _jwt.Audience);
        builder.Services.AddAuthorization();
        builder.Services.AddControllers().AddApplicationPart(typeof(DashboardController).Assembly);
        builder.Services.AddSingleton<IApplicationDbContext>(_database);
        builder.Services.AddSingleton<IAsyncQueryableExecutor>(_executor);
        builder.Services.AddSingleton<IDashboardReadService, DashboardData>();

        _app = builder.Build();
        _app.UseAuthentication();
        _app.UseRejectedBearerHandling();
        _app.UseAuthorization();
        _app.MapControllers();
        _app.MapGet(ProtectedRoute, () => Results.NoContent()).RequireAuthorization();
        await _app.StartAsync();
        _client = new HttpClient { BaseAddress = new Uri(_app.Urls.Single()) };
    }

    public async Task DisposeAsync()
    {
        _client?.Dispose();
        if (_app is not null)
            await _app.DisposeAsync();
    }

    [Fact]
    public void GeneratedToken_HasUniqueJtiAndOnlyNecessaryIdentityClaims()
    {
        var generator = new JwtTokenGenerator(Options.Create(_jwt));
        var first = new JwtSecurityTokenHandler().ReadJwtToken(generator.GenerateToken(_account).AccessToken);
        var second = new JwtSecurityTokenHandler().ReadJwtToken(generator.GenerateToken(_account).AccessToken);

        var jti = Assert.Single(first.Claims, claim => claim.Type == JwtRegisteredClaimNames.Jti).Value;
        Assert.False(string.IsNullOrWhiteSpace(jti));
        Assert.NotEqual(jti, Assert.Single(second.Claims, claim => claim.Type == JwtRegisteredClaimNames.Jti).Value);
        Assert.DoesNotContain(first.Claims, claim => claim.Type is "email" or "name" or "userCode");
        Assert.Contains(first.Claims, claim => claim.Type == ClaimTypes.Role);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("expired")]
    [InlineData("malformed")]
    [InlineData("tampered")]
    public async Task UnusableToken_ReturnsUnauthorizedWithoutLookingUpAccount(string kind)
    {
        var token = kind switch
        {
            "missing" => null,
            "expired" => ExpiredToken(),
            "malformed" => "invalid-token",
            "tampered" => ChangeSignature(IssueToken()),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };

        using var response = await GetAsync(ProtectedRoute, token);
        AssertProblem(response, HttpStatusCode.Unauthorized);
        Assert.Contains(response.Headers.WwwAuthenticate, value => value.Scheme == "Bearer");
        Assert.Equal(0, _executor.AccountLookups);
    }

    [Theory]
    [InlineData("removed", HttpStatusCode.Unauthorized)]
    [InlineData("deactivated", HttpStatusCode.Unauthorized)]
    [InlineData("role changed", HttpStatusCode.Forbidden)]
    [InlineData("zone reassigned", HttpStatusCode.Forbidden)]
    [InlineData("zone removed", HttpStatusCode.Forbidden)]
    public async Task PreviouslyValidToken_IsRecheckedOnEachRequest(string change, HttpStatusCode expected)
    {
        var token = IssueToken();
        using var before = await GetAsync(ProtectedRoute, token);
        Assert.Equal(HttpStatusCode.NoContent, before.StatusCode);

        switch (change)
        {
            case "removed": _database.Account = null; break;
            case "deactivated": _account.Status = UserStatus.Deactivated; break;
            case "role changed": _account.Role = UserRole.ZoneAdmin; break;
            case "zone reassigned": _account.ZoneId = Guid.NewGuid(); break;
            case "zone removed": _account.ZoneId = null; break;
        }

        using var after = await GetAsync(ProtectedRoute, token);
        AssertProblem(after, expected);
        Assert.Equal(2, _executor.AccountLookups);
    }

    [Fact]
    public async Task ValidToken_WithWrongRoleForResource_ReturnsForbidden()
    {
        using var response = await GetAsync(EnterpriseDashboard, IssueToken());
        AssertProblem(response, HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task ZoneAdmin_RequestingOtherZone_ReturnsForbidden()
    {
        _account.Role = UserRole.ZoneAdmin;
        using var response = await GetAsync($"/api/dashboard/zone/{Guid.NewGuid()}", IssueToken());
        AssertProblem(response, HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task EndUser_RequestingAnotherCustomersDashboard_ReturnsForbidden()
    {
        using var response = await GetAsync($"/api/dashboard/end-user?userId={Guid.NewGuid()}", IssueToken());
        AssertProblem(response, HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task ProtectedReads_RequireAuthenticationAndRejectInvalidAndStaleTokens()
    {
        _account.Role = UserRole.EnterpriseAdmin;
        var token = IssueToken();
        using var authenticated = await GetAsync(EnterpriseDashboard, token);
        Assert.Equal(HttpStatusCode.OK, authenticated.StatusCode);

        using var anonymous = await GetAsync(EnterpriseDashboard);
        AssertProblem(anonymous, HttpStatusCode.Unauthorized);
        using var invalid = await GetAsync(EnterpriseDashboard, "invalid-token");
        AssertProblem(invalid, HttpStatusCode.Unauthorized);

        _account.Role = UserRole.EndUser;
        using var stale = await GetAsync(EnterpriseDashboard, token);
        AssertProblem(stale, HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData(null, 60)]
    [InlineData(0, 60)]
    [InlineData(15, 15)]
    public void IssuedToken_UsesConfiguredLifetimeWithSixtyMinuteDefault(int? configured, int expected)
    {
        if (configured is int minutes)
            _jwt.ExpiryMinutes = minutes;

        var token = new JwtSecurityTokenHandler().ReadJwtToken(IssueToken());
        Assert.Equal(TimeSpan.FromMinutes(expected), token.ValidTo - token.ValidFrom);
    }

    private string IssueToken() =>
        new JwtTokenGenerator(Options.Create(_jwt)).GenerateToken(_account).AccessToken;

    private string ExpiredToken()
    {
        var now = DateTime.UtcNow;
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwt.SecretKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(_jwt.Issuer, _jwt.Audience,
            [new Claim(ClaimTypes.NameIdentifier, _account.Id.ToString())],
            now.AddMinutes(-5), now.AddMinutes(-2), credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static string ChangeSignature(string token)
    {
        var parts = token.Split('.');
        parts[2] = (parts[2][0] == 'a' ? 'b' : 'a') + parts[2][1..];
        return string.Join('.', parts);
    }

    private async Task<HttpResponseMessage> GetAsync(string path, string? token = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await _client.SendAsync(request);
    }

    private static void AssertProblem(HttpResponseMessage response, HttpStatusCode expected)
    {
        Assert.Equal(expected, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    private sealed class QueryExecutor : IAsyncQueryableExecutor
    {
        public int AccountLookups { get; private set; }

        public Task<T?> FirstOrDefaultAsync<T>(IQueryable<T> query, CancellationToken cancellationToken = default)
        {
            AccountLookups++;
            return Task.FromResult(query.FirstOrDefault());
        }

        public Task<int> CountAsync<T>(IQueryable<T> query, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<List<T>> ToListAsync<T>(IQueryable<T> query, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> AnyAsync<T>(IQueryable<T> query, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class DashboardData : IDashboardReadService
    {
        public Task<EndUserDashboardDto?> GetEndUserDashboardAsync(
            Guid userId, ChartTimeRange range, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("A cross-customer request reached the dashboard service.");

        public Task<ZoneDashboardDto?> GetZoneDashboardAsync(
            Guid zoneId, ChartTimeRange range, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("A cross-zone request reached the dashboard service.");

        public Task<EnterpriseDashboardDto> GetEnterpriseDashboardAsync(
            int? userBreakdownYear = null, CancellationToken cancellationToken = default) =>
            GetEnterpriseDashboardAsync(userBreakdownYear, ChartTimeRange.Month, cancellationToken);

        public Task<EnterpriseDashboardDto> GetEnterpriseDashboardAsync(
            int? userBreakdownYear, ChartTimeRange range, CancellationToken cancellationToken = default) =>
            Task.FromResult(new EnterpriseDashboardDto(0, 0, 0, 0, [], [], new UserStatusBreakdownDto(2026, 0, 0)));
    }

    private sealed class AccountDatabase(User account) : IApplicationDbContext
    {
        public User? Account { get; set; } = account;
        public IQueryable<User> Users => Account is { } user ? new[] { user }.AsQueryable() : Array.Empty<User>().AsQueryable();
        public IQueryable<Zone> Zones => throw new NotSupportedException();
        public IQueryable<Meter> Meters => throw new NotSupportedException();
        public IQueryable<MeterReading> MeterReadings => throw new NotSupportedException();
        public IQueryable<Bill> Bills => throw new NotSupportedException();
        public IQueryable<BillDay> BillDays => throw new NotSupportedException();
        public IQueryable<Alert> Alerts => throw new NotSupportedException();
        public IQueryable<Notification> Notifications => throw new NotSupportedException();
        public IQueryable<AuditLog> AuditLogs => throw new NotSupportedException();
        public IQueryable<ZoneSettings> ZoneSettings => throw new NotSupportedException();
        public IQueryable<EnterpriseSettings> EnterpriseSettings => throw new NotSupportedException();
        public IQueryable<UserNotificationPreference> UserNotificationPreferences => throw new NotSupportedException();
        public IQueryable<PasswordResetToken> PasswordResetTokens => throw new NotSupportedException();
        public IQueryable<MailMessage> MailMessages => throw new NotSupportedException();
        public void AddEntity<TEntity>(TEntity entity) where TEntity : class => throw new NotSupportedException();
        public void UpdateEntity<TEntity>(TEntity entity) where TEntity : class => throw new NotSupportedException();
        public void RemoveEntity<TEntity>(TEntity entity) where TEntity : class => throw new NotSupportedException();
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
