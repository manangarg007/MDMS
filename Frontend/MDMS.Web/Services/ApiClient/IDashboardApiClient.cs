using MDMS.Web.Models.Api;

namespace MDMS.Web.Services.ApiClient;

public interface IDashboardApiClient
{
    Task<ApiResult<EndUserDashboardApiDto>> GetEndUserDashboardAsync(
        Guid userId,
        string range,
        CancellationToken cancellationToken = default);

    Task<ApiResult<ZoneDashboardApiDto>> GetZoneDashboardAsync(
        Guid zoneId,
        string range,
        CancellationToken cancellationToken = default);

    Task<ApiResult<EnterpriseDashboardApiDto>> GetEnterpriseDashboardAsync(
        int? year = null,
        CancellationToken cancellationToken = default);
}
