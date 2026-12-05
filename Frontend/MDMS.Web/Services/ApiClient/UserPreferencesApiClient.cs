using MDMS.Web.Models.Api;

namespace MDMS.Web.Services.ApiClient;

public sealed class UserPreferencesApiClient : ApiClientBase, IUserPreferencesApiClient
{
    public UserPreferencesApiClient(HttpClient httpClient, ILogger<UserPreferencesApiClient> logger)
        : base(httpClient, logger)
    {
    }

    public Task<ApiResult<UserPreferencesApiDto>> GetMyPreferencesAsync(
        CancellationToken cancellationToken = default) =>
        GetAsync<UserPreferencesApiDto>("api/settings/me/preferences", "user preferences", cancellationToken);

    public Task<ApiResult<UserPreferencesApiDto>> UpdateMyPreferencesAsync(
        UpdateUserPreferencesApiRequest request, CancellationToken cancellationToken = default) =>
        SendJsonAsync<UserPreferencesApiDto>(HttpMethod.Patch, "api/settings/me/preferences", request,
            "update user preferences", cancellationToken);
}
