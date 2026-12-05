using MDMS.Web.Models.Api;

namespace MDMS.Web.Services.ApiClient;

public interface IUserProfileApiClient
{
    Task<ApiResult<UserProfileApiDto>> GetUserProfileAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<ApiResult<UserProfileApiDto>> UpdateUserProfileAsync(
        Guid userId, UpdateOwnProfileApiRequest request, CancellationToken cancellationToken = default);

    Task<ApiResult<UserNotificationPreferenceApiDto>> UpdateNotificationPreferencesAsync(
        Guid userId, UpdateOwnNotificationPreferencesApiRequest request, CancellationToken cancellationToken = default);

    Task<ApiResult<object>> ChangePasswordAsync(ChangeOwnPasswordApiRequest request, CancellationToken cancellationToken = default);
}

public sealed class UserProfileApiClient : ApiClientBase, IUserProfileApiClient
{
    public UserProfileApiClient(HttpClient httpClient, ILogger<UserProfileApiClient> logger)
        : base(httpClient, logger)
    {
    }

    public Task<ApiResult<UserProfileApiDto>> GetUserProfileAsync(
        Guid userId,
        CancellationToken cancellationToken = default) =>
        GetAsync<UserProfileApiDto>(
            $"api/settings/users/{userId:D}/profile",
            "user profile and notification preferences",
            cancellationToken);

    public Task<ApiResult<UserProfileApiDto>> UpdateUserProfileAsync(
        Guid userId, UpdateOwnProfileApiRequest request, CancellationToken cancellationToken = default) =>
        SendJsonAsync<UserProfileApiDto>(HttpMethod.Put, $"api/settings/users/{userId:D}/profile", request,
            "update own profile", cancellationToken);

    public Task<ApiResult<UserNotificationPreferenceApiDto>> UpdateNotificationPreferencesAsync(
        Guid userId, UpdateOwnNotificationPreferencesApiRequest request, CancellationToken cancellationToken = default) =>
        SendJsonAsync<UserNotificationPreferenceApiDto>(HttpMethod.Put,
            $"api/settings/users/{userId:D}/notification-preferences", request, "update own notification preferences", cancellationToken);

    public Task<ApiResult<object>> ChangePasswordAsync(ChangeOwnPasswordApiRequest request, CancellationToken cancellationToken = default) =>
        SendJsonForNoContentAsync(HttpMethod.Post, "api/auth/change-password", request, "change own password", cancellationToken);
}
