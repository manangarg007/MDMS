using System.Security.Claims;
using MDMS.Application.Common.Interfaces;
using MDMS.Domain.Enums;

namespace MDMS.API.Services;

public sealed class HttpContextCurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IHostEnvironment _environment;

    public HttpContextCurrentUser(
        IHttpContextAccessor httpContextAccessor,
        IHostEnvironment environment)
    {
        _httpContextAccessor = httpContextAccessor;
        _environment = environment;
    }

    public bool IsAuthenticated => UserId.HasValue && Role.HasValue;

    public Guid? UserId
    {
        get
        {
            var context = _httpContextAccessor.HttpContext;
            if (context is null) return null;

            if (context.User.Identity?.IsAuthenticated == true)
            {
                var claimValue = context.User.FindFirstValue(ClaimTypes.NameIdentifier)
                    ?? context.User.FindFirstValue("sub");
                return Guid.TryParse(claimValue, out var id) && id != Guid.Empty ? id : null;
            }

            // TEMPORARY: Development-only header fallback until JWT authentication is wired.
            if (_environment.IsDevelopment() &&
                context.Request.Headers.TryGetValue("X-Dev-User-Id", out var devHeader) &&
                Guid.TryParse(devHeader.FirstOrDefault(), out var devId) &&
                devId != Guid.Empty)
            {
                return devId;
            }

            return null;
        }
    }

    public string UserName
    {
        get
        {
            var user = _httpContextAccessor.HttpContext?.User;
            return user?.FindFirstValue(ClaimTypes.Name)
                ?? user?.FindFirstValue(ClaimTypes.Email)
                ?? string.Empty;
        }
    }

    public UserRole? Role
    {
        get
        {
            var context = _httpContextAccessor.HttpContext;
            if (context is null) return null;

            if (context.User.Identity?.IsAuthenticated == true)
            {
                var claimValue = context.User.FindFirstValue(ClaimTypes.Role)
                    ?? context.User.FindFirstValue("role");
                return TryParseRole(claimValue);
            }

            // TEMPORARY: Development-only header fallback until JWT authentication is wired.
            if (_environment.IsDevelopment() &&
                context.Request.Headers.TryGetValue("X-Dev-Role", out var devHeader))
            {
                return TryParseRole(devHeader.FirstOrDefault());
            }

            return null;
        }
    }

    public Guid? ZoneId
    {
        get
        {
            var context = _httpContextAccessor.HttpContext;
            if (context is null) return null;

            if (context.User.Identity?.IsAuthenticated == true)
            {
                var claimValue = context.User.FindFirstValue("zoneId")
                    ?? context.User.FindFirstValue("ZoneId")
                    ?? context.User.FindFirstValue("zone_id");
                return Guid.TryParse(claimValue, out var id) && id != Guid.Empty ? id : null;
            }

            // TEMPORARY: Development-only header fallback until JWT authentication is wired.
            if (_environment.IsDevelopment() &&
                context.Request.Headers.TryGetValue("X-Dev-Zone-Id", out var devHeader) &&
                Guid.TryParse(devHeader.FirstOrDefault(), out var devId) &&
                devId != Guid.Empty)
            {
                return devId;
            }

            return null;
        }
    }

    private static UserRole? TryParseRole(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        return Enum.TryParse<UserRole>(raw.Trim(), ignoreCase: true, out var role) && Enum.IsDefined(role)
            ? role
            : null;
    }
}
