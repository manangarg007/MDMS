using MDMS.Web.Models.Api;

namespace MDMS.Web.Services.ApiClient;

public interface IUserProfileApiClient
{
    Task<ApiResult<UserProfileApiDto>> GetUserProfileAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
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
}
