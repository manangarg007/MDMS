using System.Security.Claims;
using MDMS.Web.Configuration;
using MDMS.Web.Services.ApiClient;
using MDMS.Web.ViewModels.Shared;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.Web.ViewComponents;

public sealed class IdleTimeoutViewComponent(
    IEnterpriseOperationsApiClient enterpriseApiClient,
    ILogger<IdleTimeoutViewComponent> logger) : ViewComponent
{
    private const int FallbackTimeoutMinutes = 30;

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var user = HttpContext.User;
        var timeoutMinutes = FallbackTimeoutMinutes;
        var role = RoleMenuConfiguration.ParseRole(user.FindFirst(ClaimTypes.Role)?.Value);

        if (role == AppRole.EnterpriseAdmin)
        {
            var result = await enterpriseApiClient.GetEnterpriseSettingsAsync(HttpContext.RequestAborted);
            if (result.Success && result.Value is not null)
            {
                timeoutMinutes = result.Value.AutoLogoutMinutes;
            }
            else
            {
                logger.LogWarning("Enterprise idle timeout could not be loaded; using the 30-minute fallback.");
            }
        }

        return View(new IdleTimeoutViewModel(
            timeoutMinutes,
            user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "unknown"));
    }
}
