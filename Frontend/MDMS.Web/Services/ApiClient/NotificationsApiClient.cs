using System.Globalization;
using MDMS.Web.Models.Api;
using Microsoft.AspNetCore.WebUtilities;

namespace MDMS.Web.Services.ApiClient;

public interface INotificationsApiClient
{
    Task<ApiResult<PagedResultDto<NotificationApiDto>>> GetNotificationsAsync(
        Guid userId,
        bool unreadOnly,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<ApiResult<UnreadNotificationCountApiDto>> GetUnreadCountAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<ApiResult<NotificationApiDto>> MarkAsReadAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<ApiResult<MarkAllNotificationsReadApiDto>> MarkAllAsReadAsync(
        CancellationToken cancellationToken = default);
}

public sealed class NotificationsApiClient : ApiClientBase, INotificationsApiClient
{
    public NotificationsApiClient(HttpClient httpClient, ILogger<NotificationsApiClient> logger)
        : base(httpClient, logger)
    {
    }

    public Task<ApiResult<PagedResultDto<NotificationApiDto>>> GetNotificationsAsync(
        Guid userId,
        bool unreadOnly,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var uri = QueryHelpers.AddQueryString(
            "api/notifications",
            new Dictionary<string, string?>
            {
                ["userId"] = userId.ToString("D"),
                ["unreadOnly"] = unreadOnly.ToString().ToLowerInvariant(),
                ["page"] = page.ToString(CultureInfo.InvariantCulture),
                ["pageSize"] = pageSize.ToString(CultureInfo.InvariantCulture)
            });

        return GetAsync<PagedResultDto<NotificationApiDto>>(uri, "customer notifications", cancellationToken);
    }

    public Task<ApiResult<UnreadNotificationCountApiDto>> GetUnreadCountAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var uri = QueryHelpers.AddQueryString(
            "api/notifications/unread-count",
            "userId",
            userId.ToString("D"));
        return GetAsync<UnreadNotificationCountApiDto>(uri, "unread notification count", cancellationToken);
    }

    public Task<ApiResult<NotificationApiDto>> MarkAsReadAsync(
        Guid id,
        CancellationToken cancellationToken = default) =>
        SendEmptyAsync<NotificationApiDto>(
            HttpMethod.Patch,
            $"api/notifications/{id:D}/read",
            "mark notification as read",
            cancellationToken);

    public Task<ApiResult<MarkAllNotificationsReadApiDto>> MarkAllAsReadAsync(
        CancellationToken cancellationToken = default) =>
        SendEmptyAsync<MarkAllNotificationsReadApiDto>(
            HttpMethod.Patch,
            "api/notifications/read-all",
            "mark all notifications as read",
            cancellationToken);
}
