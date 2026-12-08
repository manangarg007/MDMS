using MDMS.Application.DTOs;

namespace MDMS.Application.Common.Interfaces;

public interface IPaymentService
{
    Task<RazorpayCheckoutOrderDto> CreateRazorpayOrderAsync(
        Guid billId,
        CreateRazorpayOrderRequest request,
        CancellationToken cancellationToken = default);

    Task<RazorpayPaymentResultDto> VerifyRazorpayPaymentAsync(
        VerifyRazorpayPaymentRequest request,
        CancellationToken cancellationToken = default);

    Task<RazorpayPaymentResultDto> RecordRazorpayFailureAsync(
        RecordRazorpayFailureRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PaymentTransactionDto>> GetBillPaymentsAsync(
        Guid billId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PaymentTransactionDto>> GetUserPaymentsAsync(
        CancellationToken cancellationToken = default);

    Task<PaymentTransactionDto?> GetPaymentForReceiptAsync(
        Guid transactionId,
        CancellationToken cancellationToken = default);
}
