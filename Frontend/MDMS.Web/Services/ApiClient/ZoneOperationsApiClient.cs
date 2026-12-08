using MDMS.Web.Models.Api;
using Microsoft.AspNetCore.WebUtilities;

namespace MDMS.Web.Services.ApiClient;

public sealed class ZoneOperationsApiClient : ApiClientBase, IZoneOperationsApiClient
{
    public ZoneOperationsApiClient(HttpClient httpClient, ILogger<ZoneOperationsApiClient> logger)
        : base(httpClient, logger)
    {
    }

    public Task<ApiResult<ApiFileDownload>> DownloadAlertPdfAsync(Guid alertId, CancellationToken cancellationToken = default) =>
        GetFileAsync($"api/alerts/{alertId:D}/pdf", "alert PDF", "application/pdf", $"alert-{alertId:D}.pdf", cancellationToken);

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

        return GetAsync<PagedResultDto<ZoneAlertApiDto>>(requestUri, "alerts", cancellationToken);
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

    public async Task<ApiResult<IReadOnlyList<MeterReadingApiDto>>> GetAllMeterReadingsAsync(
        Guid meterId, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken cancellationToken = default)
    {
        const int pageSize = 100;
        var readings = new List<MeterReadingApiDto>();
        for (var page = 1; ; page++)
        {
            var result = await GetMeterReadingsAsync(meterId, fromUtc, toUtc, page, pageSize, cancellationToken);
            if (!result.Success || result.Value is not { } batch)
                return result.NotFound
                    ? ApiResult<IReadOnlyList<MeterReadingApiDto>>.FromNotFound(result.Message ?? "Meter readings were not found.")
                    : ApiResult<IReadOnlyList<MeterReadingApiDto>>.FromError(
                        result.Message ?? "Meter readings could not be loaded.", result.Problem);

            readings.AddRange(batch.Items);
            if (page >= batch.TotalPages)
                return ApiResult<IReadOnlyList<MeterReadingApiDto>>.FromSuccess(readings);
        }
    }

    public async Task<ApiResult<ApiFileDownload>> DownloadZoneReportAsync(
        string format, DateOnly fromDate, DateOnly toDate, IReadOnlyList<MeterApiDto> meters,
        CancellationToken cancellationToken = default)
    {
        if (format is not ("csv" or "pdf") || fromDate > toDate || meters.Count == 0)
            return ApiResult<ApiFileDownload>.FromError("Choose a format, date range, and at least one meter.");

        var fromUtc = new DateTimeOffset(fromDate.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var toUtc = new DateTimeOffset(toDate.ToDateTime(TimeOnly.MaxValue), TimeSpan.Zero);
        var rows = new List<ZoneReportRow>();
        foreach (var meter in meters)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var result = await GetAllMeterReadingsAsync(meter.Id, fromUtc, toUtc, cancellationToken);
            if (!result.Success || result.Value is not { } readings)
                return ApiResult<ApiFileDownload>.FromError(result.Message ?? "Meter readings could not be loaded.", result.Problem);

            foreach (var day in readings.GroupBy(reading => DateOnly.FromDateTime(reading.ReadingTimestampUtc.UtcDateTime))
                         .OrderBy(group => group.Key))
            {
                var daily = day.Where(reading =>
                    !string.Equals(reading.Notes, "Hourly interval snapshot", StringComparison.OrdinalIgnoreCase)).ToArray();
                rows.Add(new(day.Key, meter.MeterNumber,
                    daily.Length > 0 ? daily.Sum(reading => reading.Consumption) : day.Sum(reading => reading.Consumption)));
            }
        }

        return ApiResult<ApiFileDownload>.FromSuccess(
            ZoneReportFiles.Create(format, fromDate, toDate, meters, rows, DateTimeOffset.UtcNow));
    }
}
