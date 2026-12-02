using MDMS.Web.Models;

namespace MDMS.Web.Services.ApiClient;

public interface IMdmsApiClient
{
    Task<T?> GetAsync<T>(string relativePath, CancellationToken cancellationToken = default);
    Task<ApiHealthResponse?> GetHealthAsync(CancellationToken cancellationToken = default);
}
