namespace MDMS.Web.Models.Api;

public sealed record AttemptMockPaymentApiRequest(string MethodLabel, bool SimulateFailure = false);

public sealed record PaymentTransactionApiDto(
    Guid Id,
    Guid BillId,
    string BillCode,
    Guid UserId,
    string ReferenceNumber,
    decimal Amount,
    string MethodLabel,
    string Status,
    string? FailureReason,
    DateTimeOffset ProcessedAtUtc);

public sealed record MockPaymentResultApiDto(
    PaymentTransactionApiDto Transaction,
    Guid BillId,
    string BillCode,
    string BillStatus,
    DateOnly? BillPaidDate);
