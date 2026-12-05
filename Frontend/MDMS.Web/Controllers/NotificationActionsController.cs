using MDMS.Web.Services.ApiClient;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.Web.Controllers;

[Authorize]
public sealed class NotificationActionsController(INotificationsApiClient notificationsApiClient) : Controller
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
                TempData["NotificationActionError"] = "This notification could not be marked as read.";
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
            TempData["NotificationActionError"] = "Notifications could not be updated.";
        }

        return RedirectToReturnUrl(returnUrl);
    }

    private IActionResult RedirectToReturnUrl(string? returnUrl) =>
        !string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : Redirect("/");
}
