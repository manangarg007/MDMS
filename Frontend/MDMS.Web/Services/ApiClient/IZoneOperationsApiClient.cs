using MDMS.Web.Models.Api;

namespace MDMS.Web.Services.ApiClient;

public interface IZoneOperationsApiClient
{
    Task<ApiResult<ApiFileDownload>> DownloadAlertPdfAsync(Guid alertId, CancellationToken cancellationToken = default);

    Task<ApiResult<ApiFileDownload>> DownloadZoneReportAsync(
        string format, DateOnly fromDate, DateOnly toDate, IReadOnlyList<MeterApiDto> meters,
        CancellationToken cancellationToken = default);

    Task<ApiResult<IReadOnlyList<MeterReadingApiDto>>> GetAllMeterReadingsAsync(
        Guid meterId, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken cancellationToken = default);
    Task<ApiResult<ZoneSettingsApiDto>> UpdateZoneSettingsAsync(
        Guid zoneId, UpdateZoneSettingsApiRequest request, CancellationToken cancellationToken = default);
    Task<ApiResult<PagedResultDto<ZoneAlertApiDto>>> GetAlertsAsync(
        Guid? zoneId,
        ZoneAlertsQuery query,
        CancellationToken cancellationToken = default);

    Task<ApiResult<ZoneSettingsApiDto>> GetZoneSettingsAsync(
        Guid zoneId,
        CancellationToken cancellationToken = default);

    Task<ApiResult<PagedResultDto<MeterApiDto>>> GetMetersAsync(
        Guid zoneId,
        int page,
        int pageSize,
        string? search,
        string? sortBy,
        string sortDirection,
        CancellationToken cancellationToken = default);

    Task<ApiResult<PagedResultDto<MeterReadingApiDto>>> GetMeterReadingsAsync(
        Guid meterId,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}
