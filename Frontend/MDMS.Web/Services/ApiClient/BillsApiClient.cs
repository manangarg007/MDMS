using System.Globalization;
using MDMS.Web.Models.Api;
using Microsoft.AspNetCore.WebUtilities;

namespace MDMS.Web.Services.ApiClient;

public interface IBillsApiClient
{
    Task<ApiResult<ApiFileDownload>> DownloadBillPdfAsync(Guid billId, CancellationToken cancellationToken = default);
    Task<ApiResult<PagedResultDto<BillApiDto>>> GetBillsAsync(
        Guid userId,
        int page,
        int pageSize,
        string? status,
        string? search,
        string? sortBy,
        string sortDirection,
        CancellationToken cancellationToken = default);

    Task<ApiResult<BillDetailsApiDto>> GetBillAsync(
        Guid billId,
        CancellationToken cancellationToken = default);
}

public sealed class BillsApiClient : ApiClientBase, IBillsApiClient
{
    public BillsApiClient(HttpClient httpClient, ILogger<BillsApiClient> logger)
        : base(httpClient, logger)
    {
    }

    public Task<ApiResult<PagedResultDto<BillApiDto>>> GetBillsAsync(
        Guid userId,
        int page,
        int pageSize,
        string? status,
        string? search,
        string? sortBy,
        string sortDirection,
        CancellationToken cancellationToken = default)
    {
        var uri = QueryHelpers.AddQueryString(
            "api/bills",
            new Dictionary<string, string?>
            {
                ["userId"] = userId.ToString("D"),
                ["page"] = page.ToString(CultureInfo.InvariantCulture),
                ["pageSize"] = pageSize.ToString(CultureInfo.InvariantCulture),
                ["status"] = status,
                ["search"] = search,
                ["sortBy"] = sortBy,
                ["sortDirection"] = sortDirection
            });

        return GetAsync<PagedResultDto<BillApiDto>>(uri, "customer bills", cancellationToken);
    }

    public Task<ApiResult<BillDetailsApiDto>> GetBillAsync(
        Guid billId,
        CancellationToken cancellationToken = default) =>
        GetAsync<BillDetailsApiDto>($"api/bills/{billId:D}", "bill details", cancellationToken);

    public Task<ApiResult<ApiFileDownload>> DownloadBillPdfAsync(Guid billId, CancellationToken cancellationToken = default) =>
        GetFileAsync($"api/bills/{billId:D}/pdf", "bill PDF", "application/pdf", $"bill-{billId:D}.pdf", cancellationToken);
}
