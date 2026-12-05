using System.Security.Claims;
using MDMS.Application.Common.Interfaces;
using MDMS.Domain.Enums;

namespace MDMS.API.Services;

public sealed class HttpContextCurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public HttpContextCurrentUser(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    private ClaimsPrincipal? Principal => _httpContextAccessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public Guid? UserId
    {
        get
        {
            var raw = Principal?.FindFirstValue(ClaimTypes.NameIdentifier)
                      ?? Principal?.FindFirstValue("sub");
            return Guid.TryParse(raw, out var id) ? id : null;
        }
    }

    // Account names and email addresses are intentionally not embedded in access tokens.
    // Audit records fall back to the stable user ID when no display name is available.
    public string UserName => string.Empty;

    public UserRole? Role =>
        Enum.TryParse<UserRole>(Principal?.FindFirstValue(ClaimTypes.Role), out var role)
            ? role
            : null;

    public Guid? ZoneId =>
        Guid.TryParse(Principal?.FindFirstValue("zoneId"), out var zoneId)
            ? zoneId
            : null;
}
