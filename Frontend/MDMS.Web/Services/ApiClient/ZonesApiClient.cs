using MDMS.Web.Models.Api;

namespace MDMS.Web.Services.ApiClient;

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
