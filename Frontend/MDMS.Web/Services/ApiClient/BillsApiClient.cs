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

    Task<ApiResult<PagedResultDto<BillApiDto>>> GetScopedBillsAsync(
        Guid? userId,
        Guid? zoneId,
        Guid? meterId,
        int page,
        int pageSize,
        string? status,
        string? billingMonth,
        string? search,
        string? sortBy,
        string sortDirection,
        CancellationToken cancellationToken = default);

    Task<ApiResult<BillDetailsApiDto>> GetBillAsync(
        Guid billId,
        CancellationToken cancellationToken = default);

    Task<ApiResult<BillDetailsApiDto>> GenerateBillAsync(
        GenerateBillApiRequest request,
        CancellationToken cancellationToken = default);

    Task<ApiResult<TariffApiDto>> GetActiveTariffAsync(
        CancellationToken cancellationToken = default);

    Task<ApiResult<RazorpayCheckoutOrderApiDto>> CreateRazorpayOrderAsync(
        Guid billId,
        CreateRazorpayOrderApiRequest request,
        CancellationToken cancellationToken = default);

    Task<ApiResult<RazorpayPaymentResultApiDto>> VerifyRazorpayPaymentAsync(
        VerifyRazorpayPaymentApiRequest request,
        CancellationToken cancellationToken = default);

    Task<ApiResult<RazorpayPaymentResultApiDto>> RecordRazorpayFailureAsync(
        RecordRazorpayFailureApiRequest request,
        CancellationToken cancellationToken = default);

    Task<ApiResult<IReadOnlyList<PaymentTransactionApiDto>>> GetBillPaymentsAsync(
        Guid billId,
        CancellationToken cancellationToken = default);

    Task<ApiResult<ApiFileDownload>> DownloadPaymentReceiptAsync(
        Guid transactionId,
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
        CancellationToken cancellationToken = default) =>
        GetScopedBillsAsync(
            userId,
            zoneId: null,
            meterId: null,
            page,
            pageSize,
            status,
            billingMonth: null,
            search,
            sortBy,
            sortDirection,
            cancellationToken);

    public Task<ApiResult<PagedResultDto<BillApiDto>>> GetScopedBillsAsync(
        Guid? userId,
        Guid? zoneId,
        Guid? meterId,
        int page,
        int pageSize,
        string? status,
        string? billingMonth,
        string? search,
        string? sortBy,
        string sortDirection,
        CancellationToken cancellationToken = default)
    {
        var query = new Dictionary<string, string?>
        {
            ["page"] = page.ToString(CultureInfo.InvariantCulture),
            ["pageSize"] = pageSize.ToString(CultureInfo.InvariantCulture),
            ["status"] = status,
            ["billingMonth"] = billingMonth,
            ["search"] = search,
            ["sortBy"] = sortBy,
            ["sortDirection"] = sortDirection
        };

        if (userId.HasValue && userId.Value != Guid.Empty)
        {
            query["userId"] = userId.Value.ToString("D");
        }

        if (zoneId.HasValue && zoneId.Value != Guid.Empty)
        {
            query["zoneId"] = zoneId.Value.ToString("D");
        }

        if (meterId.HasValue && meterId.Value != Guid.Empty)
        {
            query["meterId"] = meterId.Value.ToString("D");
        }

        var uri = QueryHelpers.AddQueryString("api/bills", query);
        return GetAsync<PagedResultDto<BillApiDto>>(uri, "bills list", cancellationToken);
    }

    public Task<ApiResult<BillDetailsApiDto>> GetBillAsync(
        Guid billId,
        CancellationToken cancellationToken = default) =>
        GetAsync<BillDetailsApiDto>($"api/bills/{billId:D}", "bill details", cancellationToken);

    public Task<ApiResult<BillDetailsApiDto>> GenerateBillAsync(
        GenerateBillApiRequest request,
        CancellationToken cancellationToken = default) =>
        SendJsonAsync<BillDetailsApiDto>(HttpMethod.Post, "api/billing/generate", request, "generate bill", cancellationToken);

    public Task<ApiResult<TariffApiDto>> GetActiveTariffAsync(
        CancellationToken cancellationToken = default) =>
        GetAsync<TariffApiDto>("api/billing/tariff", "active tariff", cancellationToken);

    public Task<ApiResult<RazorpayCheckoutOrderApiDto>> CreateRazorpayOrderAsync(
        Guid billId,
        CreateRazorpayOrderApiRequest request,
        CancellationToken cancellationToken = default) =>
        SendJsonAsync<RazorpayCheckoutOrderApiDto>(
            HttpMethod.Post,
            $"api/bills/{billId:D}/payments/razorpay/order",
            request,
            "create Razorpay order",
            cancellationToken);

    public Task<ApiResult<RazorpayPaymentResultApiDto>> VerifyRazorpayPaymentAsync(
        VerifyRazorpayPaymentApiRequest request,
        CancellationToken cancellationToken = default) =>
        SendJsonAsync<RazorpayPaymentResultApiDto>(
            HttpMethod.Post,
            "api/payments/razorpay/verify",
            request,
            "verify Razorpay payment",
            cancellationToken);

    public Task<ApiResult<RazorpayPaymentResultApiDto>> RecordRazorpayFailureAsync(
        RecordRazorpayFailureApiRequest request,
        CancellationToken cancellationToken = default) =>
        SendJsonAsync<RazorpayPaymentResultApiDto>(
            HttpMethod.Post,
            "api/payments/razorpay/failure",
            request,
            "record Razorpay failure",
            cancellationToken);

    public Task<ApiResult<IReadOnlyList<PaymentTransactionApiDto>>> GetBillPaymentsAsync(
        Guid billId,
        CancellationToken cancellationToken = default) =>
        GetAsync<IReadOnlyList<PaymentTransactionApiDto>>(
            $"api/bills/{billId:D}/payments",
            "bill payment history",
            cancellationToken);

    public Task<ApiResult<ApiFileDownload>> DownloadPaymentReceiptAsync(
        Guid transactionId,
        CancellationToken cancellationToken = default) =>
        GetFileAsync(
            $"api/payments/{transactionId:D}/receipt",
            "payment receipt",
            "application/pdf",
            $"payment-receipt-{transactionId:D}.pdf",
            cancellationToken);

    public Task<ApiResult<ApiFileDownload>> DownloadBillPdfAsync(Guid billId, CancellationToken cancellationToken = default) =>
        GetFileAsync($"api/bills/{billId:D}/pdf", "bill PDF", "application/pdf", $"bill-{billId:D}.pdf", cancellationToken);
}
