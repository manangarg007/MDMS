using System.Net.Http.Json;
using MDMS.Web.Models;

namespace MDMS.Web.Services.ApiClient;

public sealed class MdmsApiClient : IMdmsApiClient
{
    private readonly HttpClient _httpClient;

    public MdmsApiClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public Task<ApiHealthResponse?> GetHealthAsync(CancellationToken cancellationToken = default)
    {
        return _httpClient.GetFromJsonAsync<ApiHealthResponse>("api/health", cancellationToken);
    }
}
