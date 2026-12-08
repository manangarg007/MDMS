using System.Security.Cryptography;
using MDMS.Application.Common.Interfaces;
using MDMS.Domain.Enums;

namespace MDMS.Infrastructure.Payments;

/// <summary>
/// Internal simulated payment gateway for Phase 3. Does not integrate with any external payment provider.
/// </summary>
public sealed class DummyPaymentGateway : IDummyPaymentGateway
{
    public Task<DummyPaymentGatewayResult> ProcessAsync(
        DummyPaymentGatewayRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var processedAtUtc = DateTimeOffset.UtcNow;
        var suffix = Convert.ToHexString(RandomNumberGenerator.GetBytes(4));
        var referenceNumber = $"MOCK-{processedAtUtc:yyyyMMddHHmmss}-{suffix}";

        if (request.SimulateFailure)
        {
            return Task.FromResult(new DummyPaymentGatewayResult(
                PaymentStatus.Failed,
                referenceNumber,
                processedAtUtc,
                $"Simulated {request.MethodLabel} authorization failure."));
        }

        return Task.FromResult(new DummyPaymentGatewayResult(
            PaymentStatus.Succeeded,
            referenceNumber,
            processedAtUtc,
            null));
    }
}
