using MDMS.Web.Models;

namespace MDMS.Web.Services.ApiClient;

public sealed class MdmsApiClient : MdmsApiClientBase, IMdmsApiClient
{
    public MdmsApiClient(HttpClient httpClient, ILogger<MdmsApiClient> logger)
        : base(httpClient, logger)
    {
    }

    public new async Task<T?> GetAsync<T>(string relativePath, CancellationToken cancellationToken = default)
    {
        return await base.GetAsync<T>(relativePath, cancellationToken);
    }

    public async Task<ApiHealthResponse?> GetHealthAsync(CancellationToken cancellationToken = default)
    {
        return await base.GetAsync<ApiHealthResponse>("api/health", cancellationToken);
    }
}
