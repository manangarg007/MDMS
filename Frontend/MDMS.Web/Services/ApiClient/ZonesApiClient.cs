using Microsoft.AspNetCore.WebUtilities;
using MDMS.Web.Models.Api;

namespace MDMS.Web.Services.ApiClient;

public sealed class ZonesApiClient : ApiClientBase, IZonesApiClient
{
    public ZonesApiClient(HttpClient httpClient, ILogger<ZonesApiClient> logger)
        : base(httpClient, logger)
    {
    }

    public Task<ApiResult<PagedResultDto<ZoneDto>>> GetZonesAsync(
        int page,
        int pageSize,
        string? search,
        string? status,
        string? sortBy = null,
        string sortDirection = "asc",
        CancellationToken cancellationToken = default)
    {
        var query = new Dictionary<string, string?>
        {
            ["page"] = page.ToString(),
            ["pageSize"] = pageSize.ToString(),
            ["search"] = search,
            ["status"] = status,
            ["sortBy"] = sortBy,
            ["sortDirection"] = sortDirection
        };
        var requestUri = QueryHelpers.AddQueryString("api/zones", query);
        return GetAsync<PagedResultDto<ZoneDto>>(requestUri, "zones list", cancellationToken);
    }

    public Task<ApiResult<IReadOnlyList<ZoneMarkerApiDto>>> GetMarkersAsync(CancellationToken cancellationToken = default) =>
        GetAsync<IReadOnlyList<ZoneMarkerApiDto>>("api/zones/markers", "enterprise zone markers", cancellationToken);

    public Task<ApiResult<ZoneDetailsApiDto>> GetZoneAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return GetAsync<ZoneDetailsApiDto>($"api/zones/{id:D}", "zone details", cancellationToken);
    }

    public Task<ApiResult<ZoneDto>> CreateZoneAsync(CreateZoneApiRequest request, CancellationToken cancellationToken = default) =>
        SendJsonAsync<ZoneDto>(HttpMethod.Post, "api/zones", request, "create zone", cancellationToken);

    public Task<ApiResult<ZoneDto>> UpdateZoneAsync(Guid id, UpdateZoneApiRequest request, CancellationToken cancellationToken = default) =>
        SendJsonAsync<ZoneDto>(HttpMethod.Put, $"api/zones/{id:D}", request, "update zone", cancellationToken);

    public Task<ApiResult<ZoneDto>> SetZoneStatusAsync(Guid id, SetZoneStatusApiRequest request, CancellationToken cancellationToken = default) =>
        SendJsonAsync<ZoneDto>(HttpMethod.Patch, $"api/zones/{id:D}/status", request, "update zone status", cancellationToken);

    public Task<ApiResult<ZoneImpactApiDto>> GetDeactivationImpactAsync(Guid id, CancellationToken cancellationToken = default) =>
        GetAsync<ZoneImpactApiDto>($"api/zones/{id:D}/deactivation-impact", "zone status impact", cancellationToken);
}
