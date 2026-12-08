using MDMS.Application.DTOs;

namespace MDMS.Application.Common.Interfaces;

public interface IPaymentService
{
    Task<MockPaymentResultDto> AttemptMockPaymentAsync(
        Guid billId,
        AttemptMockPaymentRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PaymentTransactionDto>> GetBillPaymentsAsync(
        Guid billId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PaymentTransactionDto>> GetUserPaymentsAsync(
        CancellationToken cancellationToken = default);
}
