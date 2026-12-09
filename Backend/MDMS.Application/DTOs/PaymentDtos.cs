using MDMS.Domain.Enums;

namespace MDMS.Application.DTOs;

public sealed record CreateRazorpayOrderRequest(Guid IdempotencyKey);

public sealed record RazorpayCheckoutOrderDto(
    Guid TransactionId,
    string OrderId,
    string KeyId,
    long AmountPaise,
    string Currency,
    string BillCode,
    string Description);

public sealed record VerifyRazorpayPaymentRequest(
    string OrderId,
    string PaymentId,
    string Signature);

public sealed record RecordRazorpayFailureRequest(
    string OrderId,
    string PaymentId,
    string? FailureReason = null);

public sealed record PaymentTransactionDto(
    Guid Id,
    Guid BillId,
    string BillCode,
    Guid UserId,
    string ReferenceNumber,
    decimal BillAmount,
    decimal LateFee,
    decimal Amount,
    string MethodLabel,
    PaymentStatus Status,
    string? FailureReason,
    DateTimeOffset ProcessedAtUtc);

public sealed record RazorpayPaymentResultDto(
    PaymentTransactionDto Transaction,
    Guid BillId,
    string BillCode,
    BillStatus BillStatus,
    DateOnly? BillPaidDate);
