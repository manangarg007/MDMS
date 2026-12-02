using MDMS.Web.Models.Api;
using Microsoft.AspNetCore.WebUtilities;

namespace MDMS.Web.Services.ApiClient;

public sealed class DashboardApiClient : ApiClientBase, IDashboardApiClient
{
    public DashboardApiClient(HttpClient httpClient, ILogger<DashboardApiClient> logger)
        : base(httpClient, logger)
    {
    }

    /// <summary>
    /// Assumed contract: the endpoint accepts customerId and range query parameters and returns one ConsumptionTrend for that range.
    /// </summary>
    public Task<ApiResult<EndUserDashboardApiDto>> GetEndUserDashboardAsync(
        Guid customerId,
        string range,
        CancellationToken cancellationToken = default)
    {
        var requestUri = QueryHelpers.AddQueryString(
            "api/dashboard/end-user",
            new Dictionary<string, string?>
            {
                ["customerId"] = customerId.ToString("D"),
                ["range"] = range
            });

        return GetAsync<EndUserDashboardApiDto>(requestUri, "end-user dashboard", cancellationToken);
    }
}
