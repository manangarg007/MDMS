using MDMS.Web.Configuration;
using System.Security.Claims;
using Microsoft.AspNetCore.Hosting;

namespace MDMS.Web.Services.DevContext;

public sealed class DevContext : IDevContext
{
    private const string RoleCookieName = "mdms-development-role";
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IWebHostEnvironment _environment;

    public DevContext(
        IHttpContextAccessor httpContextAccessor,
        IConfiguration configuration,
        IWebHostEnvironment environment)
    {
        _httpContextAccessor = httpContextAccessor;
        _environment = environment;
        _configuredCustomerId = configuration["Development:CustomerId"] ?? string.Empty;
        _configuredZoneId = configuration["Development:ZoneId"] ?? string.Empty;
    }

    public DevelopmentRole CurrentRole
    {
        get
        {
            var principal = _httpContextAccessor.HttpContext?.User;
            var claimRole = principal?.FindFirst(ClaimTypes.Role)?.Value;
            if (principal?.Identity?.IsAuthenticated == true &&
                Enum.TryParse(claimRole, ignoreCase: true, out DevelopmentRole authenticatedRole) &&
                Enum.IsDefined(authenticatedRole))
            {
                return authenticatedRole;
            }

            if (!_environment.IsDevelopment())
            {
                return DevelopmentRole.EndUser;
            }

            var value = _httpContextAccessor.HttpContext?.Request.Cookies[RoleCookieName];
            return Enum.TryParse(value, ignoreCase: true, out DevelopmentRole role) && Enum.IsDefined(role)
                ? role
                : DevelopmentRole.EndUser;
        }
    }

    public string DevelopmentCustomerId =>
        _httpContextAccessor.HttpContext?.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ??
        (_environment.IsDevelopment() ? _configuredCustomerId : string.Empty);

    public string DevelopmentZoneId =>
        _httpContextAccessor.HttpContext?.User.FindFirst("zoneId")?.Value ??
        (_environment.IsDevelopment() ? _configuredZoneId : string.Empty);

    private string _configuredCustomerId = string.Empty;
    private string _configuredZoneId = string.Empty;

    public const string CookieName = RoleCookieName;
}
