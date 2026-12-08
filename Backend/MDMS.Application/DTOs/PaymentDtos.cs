using MDMS.Domain.Enums;

namespace MDMS.Application.DTOs;

public sealed record AttemptMockPaymentRequest(
    string MethodLabel,
    bool SimulateFailure = false);

public sealed record PaymentTransactionDto(
    Guid Id,
    Guid BillId,
    string BillCode,
    Guid UserId,
    string ReferenceNumber,
    decimal Amount,
    string MethodLabel,
    PaymentStatus Status,
    string? FailureReason,
    DateTimeOffset ProcessedAtUtc);

public sealed record MockPaymentResultDto(
    PaymentTransactionDto Transaction,
    Guid BillId,
    string BillCode,
    BillStatus BillStatus,
    DateOnly? BillPaidDate);
