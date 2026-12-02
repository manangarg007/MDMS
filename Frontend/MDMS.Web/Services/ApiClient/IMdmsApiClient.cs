using MDMS.Web.Models;

namespace MDMS.Web.Services.ApiClient;

public interface IMdmsApiClient
{
    Task<ApiHealthResponse?> GetHealthAsync(CancellationToken cancellationToken = default);
}
