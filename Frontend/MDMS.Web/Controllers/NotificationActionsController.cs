using System.Security.Claims;
using MDMS.Web.Resources;
using MDMS.Web.Services.ApiClient;
using MDMS.Web.ViewComponents;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Localization;

namespace MDMS.Web.Controllers;

[Authorize]
public sealed class NotificationActionsController(
    INotificationsApiClient notificationsApiClient,
    IMemoryCache memoryCache,
    IStringLocalizer<SharedResource> T) : Controller
{
    [HttpPost("/notifications/{id:guid}/read")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAsRead(
        Guid id,
        [FromForm] string? returnUrl,
        CancellationToken cancellationToken = default)
    {
        if (id != Guid.Empty)
        {
            var result = await notificationsApiClient.MarkAsReadAsync(id, cancellationToken);
            if (!result.Success)
            {
                TempData["NotificationActionError"] = T["This notification could not be marked as read."].Value;
            }
            else
            {
                InvalidateNotificationCache();
            }
        }

        return RedirectToReturnUrl(returnUrl);
    }

    [HttpPost("/notifications/read-all")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllAsRead(
        [FromForm] string? returnUrl,
        CancellationToken cancellationToken = default)
    {
        var result = await notificationsApiClient.MarkAllAsReadAsync(cancellationToken);
        if (!result.Success)
        {
            TempData["NotificationActionError"] = T["Notifications could not be updated."].Value;
        }
        else
        {
            InvalidateNotificationCache();
        }

        return RedirectToReturnUrl(returnUrl);
    }

    private IActionResult RedirectToReturnUrl(string? returnUrl) =>
        !string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : Redirect("/");

    private void InvalidateNotificationCache()
    {
        if (Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId))
            memoryCache.Remove(NotificationBellViewComponent.GetCacheKey(userId));
    }
}
