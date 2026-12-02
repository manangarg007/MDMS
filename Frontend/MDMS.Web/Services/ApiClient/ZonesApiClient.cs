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

    public Task<ApiResult<ZoneDto>> GetZoneAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return GetAsync<ZoneDto>($"api/zones/{id:D}", "zone details", cancellationToken);
    }
}



public interface IZonesApiClient
{
    Task<PagedResultDto<ZoneApiDto>> GetZonesAsync(
        ZoneQueryRequest? query = null,
        CancellationToken cancellationToken = default);

    Task<ZoneDetailsApiDto?> GetZoneByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}

public sealed class ZonesApiClient : MdmsApiClientBase, IZonesApiClient
{
    public ZonesApiClient(HttpClient httpClient, ILogger<ZonesApiClient> logger)
        : base(httpClient, logger)
    {
    }

    public async Task<PagedResultDto<ZoneApiDto>> GetZonesAsync(
        ZoneQueryRequest? query = null,
        CancellationToken cancellationToken = default)
    {
        var q = query ?? new ZoneQueryRequest();
        var url = BuildUrl("api/zones",
        [
            new("page", q.Page.ToString()),
            new("pageSize", q.PageSize.ToString()),
            new("search", q.Search),
            new("status", q.Status),
            new("adminId", q.AdminId?.ToString()),
            new("sortBy", q.SortBy),
            new("sortDirection", q.SortDirection)
        ]);

        return await GetAsync<PagedResultDto<ZoneApiDto>>(url, cancellationToken)
            ?? PagedResultDto<ZoneApiDto>.Empty(q.Page, q.PageSize);
    }

    public async Task<ZoneDetailsApiDto?> GetZoneByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return await GetAsync<ZoneDetailsApiDto>($"api/zones/{id}", cancellationToken);
    }
}
