using System.Security.Claims;
using MDMS.Web.Configuration;
using MDMS.Web.Models.Api;
using MDMS.Web.Services.ApiClient;
using MDMS.Web.ViewModels.Shared;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;

namespace MDMS.Web.ViewComponents;

public sealed class NotificationBellViewComponent(
    INotificationsApiClient notificationsApiClient,
    IMemoryCache memoryCache,
    ILogger<NotificationBellViewComponent> logger) : ViewComponent
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(15);

    public static string GetCacheKey(Guid userId) => $"MDMS.NotificationBell.{userId:D}";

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

        var cacheKey = GetCacheKey(userId);
        if (memoryCache.TryGetValue(cacheKey, out NotificationBellViewModel? cachedModel) && cachedModel is not null)
            return View(cachedModel);

        using var loadTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        loadTimeout.CancelAfter(TimeSpan.FromSeconds(3));

        Task<ApiResult<PagedResultDto<NotificationApiDto>>> notificationsTask;
        Task<ApiResult<UnreadNotificationCountApiDto>> unreadCountTask;
        try
        {
            notificationsTask = notificationsApiClient.GetNotificationsAsync(
                userId, unreadOnly: false, page: 1, pageSize: 5, loadTimeout.Token);
            unreadCountTask = notificationsApiClient.GetUnreadCountAsync(userId, loadTimeout.Token);
            await Task.WhenAll(notificationsTask, unreadCountTask);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Notification inbox timed out for the authenticated user.");
            return View(new NotificationBellViewModel([], 0, alertsPath, HasError: true));
        }

        var notifications = await notificationsTask;
        var unreadCount = await unreadCountTask;
        if (!notifications.Success || notifications.Value is null || !unreadCount.Success || unreadCount.Value is null)
        {
            logger.LogWarning("Notification inbox could not be loaded for the authenticated user.");
            return View(new NotificationBellViewModel([], 0, alertsPath, HasError: true));
        }

        var model = new NotificationBellViewModel(
            notifications.Value.Items,
            unreadCount.Value.UnreadCount,
            alertsPath,
            HasError: false);
        memoryCache.Set(cacheKey, model, CacheDuration);

        return View(model);
    }
}
