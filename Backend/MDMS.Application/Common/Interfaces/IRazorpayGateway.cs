namespace MDMS.Application.Common.Interfaces;

public sealed record RazorpayOrderRequest(
    long AmountPaise,
    string Currency,
    string Receipt,
    Guid BillId);

public sealed record RazorpayOrderResponse(
    string OrderId,
    long AmountPaise,
    string Currency);

public sealed record RazorpayPaymentDetails(
    string PaymentId,
    string OrderId,
    long AmountPaise,
    string Currency,
    string Status,
    string Method,
    long CreatedAtUnix,
    string? ErrorDescription);

public interface IRazorpayGateway
{
    string KeyId { get; }
    string Currency { get; }
    bool IsConfigured { get; }
    bool VerifyPaymentSignature(string orderId, string paymentId, string signature);
    Task<RazorpayOrderResponse> CreateOrderAsync(RazorpayOrderRequest request, CancellationToken cancellationToken = default);
    Task<RazorpayPaymentDetails> GetPaymentAsync(string paymentId, CancellationToken cancellationToken = default);
    Task<RazorpayPaymentDetails> CapturePaymentAsync(string paymentId, long amountPaise, CancellationToken cancellationToken = default);
}
