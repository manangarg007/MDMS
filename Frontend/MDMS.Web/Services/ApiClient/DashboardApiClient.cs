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
    /// The Backend accepts userId and range query parameters and returns one ConsumptionTrend for that range.
    /// </summary>
    public Task<ApiResult<EndUserDashboardApiDto>> GetEndUserDashboardAsync(
        Guid userId,
        string range,
        CancellationToken cancellationToken = default)
    {
        var requestUri = QueryHelpers.AddQueryString(
            "api/dashboard/end-user",
            new Dictionary<string, string?>
            {
                ["userId"] = userId.ToString("D"),
                ["range"] = range
            });

        return GetAsync<EndUserDashboardApiDto>(requestUri, "end-user dashboard", cancellationToken);
    }

    public Task<ApiResult<ZoneDashboardApiDto>> GetZoneDashboardAsync(
        Guid zoneId,
        string range,
        CancellationToken cancellationToken = default)
    {
        var requestUri = QueryHelpers.AddQueryString(
            $"api/dashboard/zone/{zoneId:D}",
            new Dictionary<string, string?>
            {
                ["range"] = range
            });

        return GetAsync<ZoneDashboardApiDto>(requestUri, "zone dashboard", cancellationToken);
    }

    public Task<ApiResult<EnterpriseDashboardApiDto>> GetEnterpriseDashboardAsync(
        int? year = null,
        CancellationToken cancellationToken = default)
    {
        var requestUri = QueryHelpers.AddQueryString("api/dashboard/enterprise", new Dictionary<string, string?>
        {
            ["year"] = year?.ToString()
        });

        return GetAsync<EnterpriseDashboardApiDto>(requestUri, "enterprise dashboard", cancellationToken);
    }
}
