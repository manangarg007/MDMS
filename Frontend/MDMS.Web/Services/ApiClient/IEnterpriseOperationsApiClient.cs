using MDMS.Web.Models.Api;

namespace MDMS.Web.Services.ApiClient;

public interface IEnterpriseOperationsApiClient
{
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
