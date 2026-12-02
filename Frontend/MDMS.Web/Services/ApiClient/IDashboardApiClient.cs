using MDMS.Web.Models.Api;

namespace MDMS.Web.Services.ApiClient;

public interface IDashboardApiClient
{
    Task<ApiResult<EndUserDashboardApiDto>> GetEndUserDashboardAsync(
        Guid customerId,
        string range,
        CancellationToken cancellationToken = default);
}
