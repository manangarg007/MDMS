using MDMS.Web.Models.Api;

namespace MDMS.Web.Services.ApiClient;

public interface IMetersApiClient
{
    Task<PagedResultDto<MeterApiDto>> GetMetersAsync(
        MeterQueryRequest? query = null,
        CancellationToken cancellationToken = default);

    Task<MeterDetailsApiDto?> GetMeterByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<PagedResultDto<MeterReadingApiDto>> GetMeterReadingsAsync(
        Guid meterId,
        MeterReadingQueryRequest? query = null,
        CancellationToken cancellationToken = default);
}

public sealed class MetersApiClient : MdmsApiClientBase, IMetersApiClient
{
    public MetersApiClient(HttpClient httpClient, ILogger<MetersApiClient> logger)
        : base(httpClient, logger)
    {
    }

    public async Task<PagedResultDto<MeterApiDto>> GetMetersAsync(
        MeterQueryRequest? query = null,
        CancellationToken cancellationToken = default)
    {
        var q = query ?? new MeterQueryRequest();
        var url = BuildUrl("api/meters",
        [
            new("zoneId", q.ZoneId?.ToString()),
            new("ownerId", q.OwnerId?.ToString()),
            new("page", q.Page.ToString()),
            new("pageSize", q.PageSize.ToString()),
            new("search", q.Search),
            new("status", q.Status),
            new("tariffCategory", q.TariffCategory),
            new("sortBy", q.SortBy),
            new("sortDirection", q.SortDirection)
        ]);

        return await GetAsync<PagedResultDto<MeterApiDto>>(url, cancellationToken)
            ?? PagedResultDto<MeterApiDto>.Empty(q.Page, q.PageSize);
    }

    public async Task<MeterDetailsApiDto?> GetMeterByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return await GetAsync<MeterDetailsApiDto>($"api/meters/{id}", cancellationToken);
    }

    public async Task<PagedResultDto<MeterReadingApiDto>> GetMeterReadingsAsync(
        Guid meterId,
        MeterReadingQueryRequest? query = null,
        CancellationToken cancellationToken = default)
    {
        var q = query ?? new MeterReadingQueryRequest();
        var url = BuildUrl($"api/meters/{meterId}/readings",
        [
            new("fromUtc", q.FromUtc?.ToString("O")),
            new("toUtc", q.ToUtc?.ToString("O")),
            new("page", q.Page.ToString()),
            new("pageSize", q.PageSize.ToString())
        ]);

        return await GetAsync<PagedResultDto<MeterReadingApiDto>>(url, cancellationToken)
            ?? PagedResultDto<MeterReadingApiDto>.Empty(q.Page, q.PageSize);
    }
}
