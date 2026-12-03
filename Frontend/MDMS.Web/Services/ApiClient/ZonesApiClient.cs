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

    public Task<ApiResult<ZoneDetailsApiDto>> GetZoneAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return GetAsync<ZoneDetailsApiDto>($"api/zones/{id:D}", "zone details", cancellationToken);
    }
}
