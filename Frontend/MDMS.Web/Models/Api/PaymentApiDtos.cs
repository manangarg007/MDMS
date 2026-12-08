namespace MDMS.Web.Models.Api;

public sealed record CreateRazorpayOrderApiRequest(Guid IdempotencyKey);

public sealed record RazorpayCheckoutOrderApiDto(
    Guid TransactionId,
    string OrderId,
    string KeyId,
    long AmountPaise,
    string Currency,
    string BillCode,
    string Description);

public sealed record VerifyRazorpayPaymentApiRequest(
    string OrderId,
    string PaymentId,
    string Signature);

public sealed record RecordRazorpayFailureApiRequest(
    string OrderId,
    string PaymentId,
    string? FailureReason = null);

public sealed record RazorpayPaymentResultApiDto(
    PaymentTransactionApiDto Transaction,
    Guid BillId,
    string BillCode,
    string BillStatus,
    DateOnly? BillPaidDate);

public sealed record PaymentTransactionApiDto(
    Guid Id,
    Guid BillId,
    string BillCode,
    Guid UserId,
    string ReferenceNumber,
    decimal BillAmount,
    decimal LateFee,
    decimal Amount,
    string MethodLabel,
    string Status,
    string? FailureReason,
    DateTimeOffset ProcessedAtUtc);
