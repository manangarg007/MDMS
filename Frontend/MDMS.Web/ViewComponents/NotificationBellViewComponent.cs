using System.Security.Claims;
using MDMS.Web.Configuration;
using MDMS.Web.Models.Api;
using MDMS.Web.Services.ApiClient;
using MDMS.Web.ViewModels.Shared;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.Web.ViewComponents;

public sealed class NotificationBellViewComponent(
    INotificationsApiClient notificationsApiClient,
    ILogger<NotificationBellViewComponent> logger) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var cancellationToken = HttpContext.RequestAborted;
        var role = RoleMenuConfiguration.ParseRole(HttpContext.User.FindFirst(ClaimTypes.Role)?.Value)
            ?? AppRole.EndUser;
        var alertsPath = RoleMenuConfiguration.GetItems(role)
            .FirstOrDefault(item => item.Action == "Alerts")?.Path ?? "/user/alerts";

        if (!Guid.TryParse(HttpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId) ||
            userId == Guid.Empty)
        {
            logger.LogWarning("Notification inbox was not loaded because the authenticated user ID is missing or invalid.");
            return View(new NotificationBellViewModel([], 0, alertsPath, HasError: true));
        }

        var notificationsTask = notificationsApiClient.GetNotificationsAsync(
            userId, unreadOnly: false, page: 1, pageSize: 5, cancellationToken);
        var unreadCountTask = notificationsApiClient.GetUnreadCountAsync(userId, cancellationToken);
        await Task.WhenAll(notificationsTask, unreadCountTask);

        var notifications = await notificationsTask;
        var unreadCount = await unreadCountTask;
        if (!notifications.Success || notifications.Value is null || !unreadCount.Success || unreadCount.Value is null)
        {
            logger.LogWarning("Notification inbox could not be loaded for the authenticated user.");
            return View(new NotificationBellViewModel([], 0, alertsPath, HasError: true));
        }

        return View(new NotificationBellViewModel(
            notifications.Value.Items,
            unreadCount.Value.UnreadCount,
            alertsPath,
            HasError: false));
    }
}
