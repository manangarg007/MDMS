using MDMS.Web.Models.Api;
using Microsoft.AspNetCore.WebUtilities;

namespace MDMS.Web.Services.ApiClient;

public interface IMeterCommandsApiClient
{
    Task<ApiResult<BulkCommandRequestSummaryApiDto>> CreateBulkCommandAsync(
        CreateBulkCommandApiRequest request,
        CancellationToken cancellationToken = default);

    Task<ApiResult<BulkCommandRequestSummaryApiDto>> GetBulkCommandRequestByIdAsync(
        Guid requestId,
        CancellationToken cancellationToken = default);

    Task<ApiResult<PagedResultDto<BulkCommandRequestSummaryApiDto>>> GetRecentBulkCommandsAsync(
        CancellationToken cancellationToken = default);

    Task<ApiResult<PagedResultDto<MeterCommandApiDto>>> GetMeterCommandsAsync(
        Guid requestId,
        MeterCommandsQueryRequest? query = null,
        CancellationToken cancellationToken = default);
}

public sealed class MeterCommandsApiClient : ApiClientBase, IMeterCommandsApiClient
{
    public MeterCommandsApiClient(HttpClient httpClient, ILogger<MeterCommandsApiClient> logger)
        : base(httpClient, logger)
    {
    }

    public Task<ApiResult<BulkCommandRequestSummaryApiDto>> CreateBulkCommandAsync(
        CreateBulkCommandApiRequest request,
        CancellationToken cancellationToken = default) =>
        SendJsonAsync<BulkCommandRequestSummaryApiDto>(
            HttpMethod.Post,
            "api/meter-commands/bulk",
            request,
            "create bulk meter command",
            cancellationToken);

    public Task<ApiResult<BulkCommandRequestSummaryApiDto>> GetBulkCommandRequestByIdAsync(
        Guid requestId,
        CancellationToken cancellationToken = default) =>
        GetAsync<BulkCommandRequestSummaryApiDto>(
            $"api/meter-commands/{requestId:D}",
            "bulk meter command status",
            cancellationToken);

    public Task<ApiResult<PagedResultDto<BulkCommandRequestSummaryApiDto>>> GetRecentBulkCommandsAsync(
        CancellationToken cancellationToken = default) =>
        GetAsync<PagedResultDto<BulkCommandRequestSummaryApiDto>>(
            "api/meter-commands/recent",
            "recent bulk meter commands",
            cancellationToken);

    public Task<ApiResult<PagedResultDto<MeterCommandApiDto>>> GetMeterCommandsAsync(
        Guid requestId,
        MeterCommandsQueryRequest? query = null,
        CancellationToken cancellationToken = default)
    {
        var q = query ?? new MeterCommandsQueryRequest();
        var parameters = new Dictionary<string, string?>
        {
            ["page"] = q.Page.ToString(),
            ["pageSize"] = q.PageSize.ToString(),
            ["sortDirection"] = q.SortDirection
        };

        if (!string.IsNullOrWhiteSpace(q.Status))
        {
            parameters["status"] = q.Status;
        }

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            parameters["search"] = q.Search;
        }

        if (!string.IsNullOrWhiteSpace(q.SortBy))
        {
            parameters["sortBy"] = q.SortBy;
        }

        var uri = QueryHelpers.AddQueryString($"api/meter-commands/{requestId:D}/commands", parameters);
        return GetAsync<PagedResultDto<MeterCommandApiDto>>(uri, "bulk meter command results", cancellationToken);
    }
}
