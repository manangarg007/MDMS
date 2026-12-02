using System.Globalization;
using MDMS.Web.Models.Api;
using Microsoft.AspNetCore.WebUtilities;

namespace MDMS.Web.Services.ApiClient;

public interface IMeterDataApiClient
{
    Task<ApiResult<PagedResultDto<MeterApiDto>>> GetCustomerMetersAsync(
        Guid userId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<ApiResult<PagedResultDto<MeterReadingApiDto>>> GetReadingsAsync(
        Guid meterId,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}

public sealed class MeterDataApiClient : ApiClientBase, IMeterDataApiClient
{
    public MeterDataApiClient(HttpClient httpClient, ILogger<MeterDataApiClient> logger)
        : base(httpClient, logger)
    {
    }

    public Task<ApiResult<PagedResultDto<MeterApiDto>>> GetCustomerMetersAsync(
        Guid userId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var uri = QueryHelpers.AddQueryString(
            "api/meters",
            new Dictionary<string, string?>
            {
                ["ownerId"] = userId.ToString("D"),
                ["page"] = page.ToString(CultureInfo.InvariantCulture),
                ["pageSize"] = pageSize.ToString(CultureInfo.InvariantCulture),
                ["sortBy"] = "meterNumber"
            });

        return GetAsync<PagedResultDto<MeterApiDto>>(uri, "customer meters", cancellationToken);
    }

    public Task<ApiResult<PagedResultDto<MeterReadingApiDto>>> GetReadingsAsync(
        Guid meterId,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var uri = QueryHelpers.AddQueryString(
            $"api/meters/{meterId:D}/readings",
            new Dictionary<string, string?>
            {
                ["fromUtc"] = fromUtc.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
                ["toUtc"] = toUtc.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
                ["page"] = page.ToString(CultureInfo.InvariantCulture),
                ["pageSize"] = pageSize.ToString(CultureInfo.InvariantCulture)
            });

        return GetAsync<PagedResultDto<MeterReadingApiDto>>(uri, "meter readings", cancellationToken);
    }
}
