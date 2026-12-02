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
}
