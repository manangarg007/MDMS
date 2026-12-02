using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using MDMS.Web.Models;

namespace MDMS.Web.Services.ApiClient;

public sealed class MdmsApiClient : IMdmsApiClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly HttpClient _httpClient;

    public MdmsApiClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<T?> GetAsync<T>(string relativePath, CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.GetAsync(relativePath.TrimStart('/'), cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return default;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken);
    }

    public async Task<ApiHealthResponse?> GetHealthAsync(CancellationToken cancellationToken = default)
    {
        return await GetAsync<ApiHealthResponse>("api/health", cancellationToken);
    }
}
