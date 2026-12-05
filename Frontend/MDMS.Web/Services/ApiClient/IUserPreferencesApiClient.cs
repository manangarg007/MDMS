using MDMS.Web.Models.Api;

namespace MDMS.Web.Services.ApiClient;

public interface IUserPreferencesApiClient
{
    Task<ApiResult<UserPreferencesApiDto>> GetMyPreferencesAsync(CancellationToken cancellationToken = default);

    Task<ApiResult<UserPreferencesApiDto>> UpdateMyPreferencesAsync(
        UpdateUserPreferencesApiRequest request, CancellationToken cancellationToken = default);
}
