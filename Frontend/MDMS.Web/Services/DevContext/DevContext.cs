using MDMS.Web.Configuration;

namespace MDMS.Web.Services.DevContext;

public sealed class DevContext : IDevContext
{
    private const string RoleCookieName = "mdms-development-role";
    private readonly IHttpContextAccessor _httpContextAccessor;

    public DevContext(IHttpContextAccessor httpContextAccessor, IConfiguration configuration)
    {
        _httpContextAccessor = httpContextAccessor;
        DevelopmentCustomerId = configuration["Development:CustomerId"] ?? string.Empty;
        DevelopmentZoneId = configuration["Development:ZoneId"] ?? string.Empty;
    }

    public DevelopmentRole CurrentRole
    {
        get
        {
            var value = _httpContextAccessor.HttpContext?.Request.Cookies[RoleCookieName];
            return Enum.TryParse(value, ignoreCase: true, out DevelopmentRole role) && Enum.IsDefined(role)
                ? role
                : DevelopmentRole.EndUser;
        }
    }

    public string DevelopmentCustomerId { get; }
    public string DevelopmentZoneId { get; }

    public const string CookieName = RoleCookieName;
}
