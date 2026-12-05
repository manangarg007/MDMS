using MDMS.Web.Models.Api;

namespace MDMS.Web.Services.ApiClient;

public interface IEnterpriseOperationsApiClient
{
    Task<ApiResult<ApiFileDownload>> DownloadAuditLogsAsync(
        string format, Guid? userId, string? status, DateTimeOffset fromUtc, DateTimeOffset toUtc,
        string? search, string? sortBy, string sortDirection, CancellationToken cancellationToken = default);
    Task<ApiResult<EnterpriseSettingsApiDto>> UpdateEnterpriseSettingsAsync(
        UpdateEnterpriseSettingsApiRequest request, CancellationToken cancellationToken = default);
    Task<ApiResult<MeterDetailsApiDto>> GetMeterAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ApiResult<MeterApiDto>> UpdateMeterAsync(Guid id, UpdateEnterpriseMeterApiRequest request, CancellationToken cancellationToken = default);
    Task<ApiResult<MeterApiDto>> SetMeterStatusAsync(Guid id, SetEnterpriseStatusApiRequest request, CancellationToken cancellationToken = default);
    Task<ApiResult<EnterpriseUserApiDto>> UpdateUserAsync(Guid id, UpdateEnterpriseUserApiRequest request, CancellationToken cancellationToken = default);
    Task<ApiResult<EnterpriseUserApiDto>> SetUserStatusAsync(Guid id, SetEnterpriseStatusApiRequest request, CancellationToken cancellationToken = default);
    Task<ApiResult<PagedResultDto<MeterApiDto>>> GetMetersAsync(
        int page, int pageSize, string? search, Guid? zoneId, string? status,
        string? sortBy, string sortDirection, CancellationToken cancellationToken = default);

    Task<ApiResult<PagedResultDto<EnterpriseUserApiDto>>> GetUsersAsync(
        int page, int pageSize, string? search, string? role, string? status,
        string? sortBy, string sortDirection, CancellationToken cancellationToken = default);

    Task<ApiResult<PagedResultDto<EnterpriseAuditLogApiDto>>> GetAuditLogsAsync(
        Guid? userId, string? status, DateTimeOffset? fromUtc, DateTimeOffset? toUtc,
        int page, int pageSize, string? search, string? sortBy, string sortDirection,
        CancellationToken cancellationToken = default);

    Task<ApiResult<EnterpriseSettingsApiDto>> GetEnterpriseSettingsAsync(
        CancellationToken cancellationToken = default);

}
