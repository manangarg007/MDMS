using MDMS.Domain.Enums;

namespace MDMS.Application.Common.Interfaces;

public sealed record DummyPaymentGatewayRequest(
    Guid BillId,
    Guid UserId,
    decimal Amount,
    string MethodLabel,
    bool SimulateFailure);

public sealed record DummyPaymentGatewayResult(
    PaymentStatus Status,
    string ReferenceNumber,
    DateTimeOffset ProcessedAtUtc,
    string? FailureReason);

public interface IDummyPaymentGateway
{
    Task<DummyPaymentGatewayResult> ProcessAsync(
        DummyPaymentGatewayRequest request,
        CancellationToken cancellationToken = default);
}
