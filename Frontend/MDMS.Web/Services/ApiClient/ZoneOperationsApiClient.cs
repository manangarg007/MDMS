using MDMS.Web.Models.Api;
using Microsoft.AspNetCore.WebUtilities;

namespace MDMS.Web.Services.ApiClient;

public sealed class ZoneOperationsApiClient : ApiClientBase, IZoneOperationsApiClient
{
    public ZoneOperationsApiClient(HttpClient httpClient, ILogger<ZoneOperationsApiClient> logger)
        : base(httpClient, logger)
    {
    }

    public Task<ApiResult<PagedResultDto<ZoneAlertApiDto>>> GetAlertsAsync(
        Guid? zoneId,
        ZoneAlertsQuery query,
        CancellationToken cancellationToken = default)
    {
        var requestUri = QueryHelpers.AddQueryString("api/alerts", new Dictionary<string, string?>
        {
            ["zoneId"] = zoneId?.ToString("D"),
            ["page"] = query.Page.ToString(),
            ["pageSize"] = query.PageSize.ToString(),
            ["search"] = query.Search,
            ["severity"] = query.Severity,
            ["status"] = query.Status,
            ["sortBy"] = query.SortBy,
            ["sortDirection"] = query.SortDirection
        });

        return GetAsync<PagedResultDto<ZoneAlertApiDto>>(requestUri, "zone alerts", cancellationToken);
    }

    public Task<ApiResult<ZoneSettingsApiDto>> GetZoneSettingsAsync(
        Guid zoneId,
        CancellationToken cancellationToken = default) =>
        GetAsync<ZoneSettingsApiDto>($"api/settings/zones/{zoneId:D}", "zone settings", cancellationToken);

    public Task<ApiResult<ZoneSettingsApiDto>> UpdateZoneSettingsAsync(
        Guid zoneId, UpdateZoneSettingsApiRequest request, CancellationToken cancellationToken = default) =>
        SendJsonAsync<ZoneSettingsApiDto>(HttpMethod.Put, $"api/settings/zones/{zoneId:D}", request,
            "update zone settings", cancellationToken);

    public Task<ApiResult<PagedResultDto<MeterApiDto>>> GetMetersAsync(
        Guid zoneId,
        int page,
        int pageSize,
        string? search,
        string? sortBy,
        string sortDirection,
        CancellationToken cancellationToken = default)
    {
        var requestUri = QueryHelpers.AddQueryString("api/meters", new Dictionary<string, string?>
        {
            ["zoneId"] = zoneId.ToString("D"),
            ["page"] = page.ToString(),
            ["pageSize"] = pageSize.ToString(),
            ["search"] = search,
            ["sortBy"] = sortBy,
            ["sortDirection"] = sortDirection
        });

        return GetAsync<PagedResultDto<MeterApiDto>>(requestUri, "zone report meters", cancellationToken);
    }

    public Task<ApiResult<PagedResultDto<MeterReadingApiDto>>> GetMeterReadingsAsync(
        Guid meterId,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var requestUri = QueryHelpers.AddQueryString($"api/meters/{meterId:D}/readings", new Dictionary<string, string?>
        {
            ["fromUtc"] = fromUtc.ToString("O"),
            ["toUtc"] = toUtc.ToString("O"),
            ["page"] = page.ToString(),
            ["pageSize"] = pageSize.ToString()
        });

        return GetAsync<PagedResultDto<MeterReadingApiDto>>(requestUri, "meter consumption readings", cancellationToken);
    }
}
