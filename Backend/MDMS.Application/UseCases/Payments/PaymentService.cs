using MDMS.Application.Common.Audit;
using MDMS.Application.Common.Exceptions;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.DTOs;
using MDMS.Domain.Common;
using MDMS.Domain.Configuration;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;

namespace MDMS.Application.UseCases.Payments;

public sealed class PaymentService : IPaymentService
{
    private readonly IApplicationDbContext _db;
    private readonly IAsyncQueryableExecutor _executor;
    private readonly ICurrentUser _currentUser;
    private readonly IRazorpayGateway _razorpayGateway;
    private readonly BillingTariffOptions _billing;
    private readonly INotificationService? _notifications;

    public PaymentService(
        IApplicationDbContext db,
        IAsyncQueryableExecutor executor,
        ICurrentUser currentUser,
        IRazorpayGateway razorpayGateway,
        BillingTariffOptions billing,
        INotificationService? notifications = null)
    {
        _db = db;
        _executor = executor;
        _currentUser = currentUser;
        _razorpayGateway = razorpayGateway;
        _billing = billing;
        _notifications = notifications;
    }

    public async Task<RazorpayCheckoutOrderDto> CreateRazorpayOrderAsync(
        Guid billId,
        CreateRazorpayOrderRequest request,
        CancellationToken cancellationToken = default)
    {
        var callerId = RequireAuthenticatedUserId();
        if (!_razorpayGateway.IsConfigured)
            throw new DomainValidationException("Razorpay test keys are not configured on the API.");
        if (billId == Guid.Empty || request.IdempotencyKey == Guid.Empty)
            throw new DomainValidationException("A valid bill and payment request key are required.");

        var bill = await _executor.FirstOrDefaultAsync(
            _db.Bills.Where(b => b.Id == billId), cancellationToken);
        if (bill is null) throw new ResourceNotFoundException($"Bill '{billId}' was not found.");
        if (bill.UserId != callerId)
            throw new ForbiddenAccessException("Only the owner of the bill can initiate a payment.");
        if (bill.Status == BillStatus.Paid)
            throw new DomainValidationException("This bill has already been paid.");

        var lateFee = _billing.GetLateFee(bill.Status, bill.DueDate, DateOnly.FromDateTime(DateTime.UtcNow));
        var existingRequest = await _executor.FirstOrDefaultAsync(
            _db.PaymentTransactions.Where(t => t.IdempotencyKey == request.IdempotencyKey),
            cancellationToken);
        if (existingRequest is not null)
        {
            if (existingRequest.BillId != bill.Id || existingRequest.UserId != callerId)
                throw new ForbiddenAccessException("This payment request key has already been used.");
            if (existingRequest.Status == PaymentStatus.Pending && existingRequest.GatewayOrderId is not null)
                return ReuseCheckoutOrder(existingRequest, bill, lateFee);
            throw new DomainValidationException("This payment request was already completed. Refresh the page to retry.");
        }

        var succeeded = await _executor.AnyAsync(
            _db.PaymentTransactions.Where(t => t.BillId == bill.Id && t.Status == PaymentStatus.Succeeded),
            cancellationToken);
        if (succeeded) throw new DomainValidationException("A successful payment has already been recorded for this bill.");

        // Reuse an open order so multiple tabs or rapid clicks do not create multiple payable orders.
        var pendingOrder = await _executor.FirstOrDefaultAsync(
            _db.PaymentTransactions.Where(t => t.BillId == bill.Id && t.UserId == callerId && t.Status == PaymentStatus.Pending),
            cancellationToken);
        if (pendingOrder is not null && pendingOrder.GatewayOrderId is not null)
            return ReuseCheckoutOrder(pendingOrder, bill, lateFee);

        var totalAmount = bill.Amount + lateFee;
        var amountPaiseDecimal = decimal.Round(totalAmount * 100m, 0, MidpointRounding.AwayFromZero);
        if (amountPaiseDecimal < 100m || amountPaiseDecimal > long.MaxValue)
            throw new DomainValidationException("Razorpay requires a payment amount of at least INR 1.00.");
        var amountPaise = decimal.ToInt64(amountPaiseDecimal);

        var transaction = new PaymentTransaction(Guid.NewGuid())
        {
            BillId = bill.Id,
            UserId = callerId,
            IdempotencyKey = request.IdempotencyKey,
            ReferenceNumber = $"PENDING-{Guid.NewGuid():N}"[..40],
            BillAmount = bill.Amount,
            LateFee = lateFee,
            Amount = totalAmount,
            MethodLabel = "Razorpay Checkout",
            Status = PaymentStatus.Pending,
            ProcessedAtUtc = DateTimeOffset.UtcNow
        };

        var order = await _razorpayGateway.CreateOrderAsync(
            new RazorpayOrderRequest(amountPaise, _razorpayGateway.Currency, transaction.Id.ToString("N"), bill.Id),
            cancellationToken);
        transaction.GatewayOrderId = order.OrderId;
        transaction.ReferenceNumber = order.OrderId;

        await _db.ExecuteInTransactionAsync(async ct =>
        {
            var alreadyPaid = await _executor.AnyAsync(
                _db.PaymentTransactions.Where(t => t.BillId == bill.Id && t.Status == PaymentStatus.Succeeded), ct);
            if (alreadyPaid) throw new DomainValidationException("A successful payment has already been recorded for this bill.");

            var anotherPending = await _executor.AnyAsync(
                _db.PaymentTransactions.Where(t => t.BillId == bill.Id && t.Status == PaymentStatus.Pending), ct);
            if (anotherPending) throw new DomainValidationException("A checkout is already open for this bill. Return to it or refresh the payment page.");

            _db.AddEntity(transaction);
            await _db.SaveChangesAsync(ct);
        }, cancellationToken);

        return ToCheckoutOrder(transaction, bill);
    }

    public async Task<RazorpayPaymentResultDto> VerifyRazorpayPaymentAsync(
        VerifyRazorpayPaymentRequest request,
        CancellationToken cancellationToken = default)
    {
        var callerId = RequireAuthenticatedUserId();
        var transaction = await FindOwnedOrderAsync(request.OrderId, callerId, cancellationToken);
        if (transaction.Status == PaymentStatus.Succeeded && transaction.GatewayPaymentId == request.PaymentId)
            return await CreateResultAsync(transaction, cancellationToken);
        if (transaction.Status != PaymentStatus.Pending)
            throw new DomainValidationException("This payment attempt is no longer pending.");
        if (!_razorpayGateway.VerifyPaymentSignature(request.OrderId, request.PaymentId, request.Signature))
            throw new ForbiddenAccessException("Razorpay payment signature verification failed.");

        var payment = await _razorpayGateway.GetPaymentAsync(request.PaymentId, cancellationToken);
        ValidatePaymentMatchesOrder(transaction, payment);

        if (string.Equals(payment.Status, "authorized", StringComparison.OrdinalIgnoreCase))
        {
            var bill = await _executor.FirstOrDefaultAsync(
                _db.Bills.Where(b => b.Id == transaction.BillId), cancellationToken)
                ?? throw new ResourceNotFoundException($"Bill '{transaction.BillId}' was not found.");
            var paymentDate = DateOnly.FromDateTime(PaymentTime(payment).UtcDateTime);
            EnsureCurrentCheckoutAmount(transaction, bill, _billing.GetLateFee(bill.Status, bill.DueDate, paymentDate));
            payment = await _razorpayGateway.CapturePaymentAsync(payment.PaymentId, payment.AmountPaise, cancellationToken);
            ValidatePaymentMatchesOrder(transaction, payment);
        }

        if (string.Equals(payment.Status, "failed", StringComparison.OrdinalIgnoreCase))
            return await CompleteFailureAsync(transaction, payment, payment.ErrorDescription ?? "Razorpay declined the payment.", cancellationToken);

        if (!string.Equals(payment.Status, "captured", StringComparison.OrdinalIgnoreCase))
            throw new DomainValidationException("Razorpay has not confirmed a captured payment yet. Refresh payment status before retrying.");

        return await CompleteSuccessAsync(transaction, payment, cancellationToken);
    }

    public async Task<RazorpayPaymentResultDto> RecordRazorpayFailureAsync(
        RecordRazorpayFailureRequest request,
        CancellationToken cancellationToken = default)
    {
        var callerId = RequireAuthenticatedUserId();
        var transaction = await FindOwnedOrderAsync(request.OrderId, callerId, cancellationToken);
        if (transaction.Status == PaymentStatus.Failed && transaction.GatewayPaymentId == request.PaymentId)
            return await CreateResultAsync(transaction, cancellationToken);
        if (transaction.Status != PaymentStatus.Pending)
            throw new DomainValidationException("This payment attempt is no longer pending.");

        var payment = await _razorpayGateway.GetPaymentAsync(request.PaymentId, cancellationToken);
        ValidatePaymentMatchesOrder(transaction, payment);
        if (!string.Equals(payment.Status, "failed", StringComparison.OrdinalIgnoreCase))
            throw new DomainValidationException("Razorpay has not confirmed that this payment failed.");

        return await CompleteFailureAsync(
            transaction,
            payment,
            payment.ErrorDescription ?? request.FailureReason ?? "Razorpay declined the payment. Please retry.",
            cancellationToken);
    }

    public async Task<IReadOnlyList<PaymentTransactionDto>> GetBillPaymentsAsync(
        Guid billId,
        CancellationToken cancellationToken = default)
    {
        var callerId = RequireAuthenticatedUserId();
        if (billId == Guid.Empty) throw new DomainValidationException("Bill ID is required.");

        var bill = await _executor.FirstOrDefaultAsync(
            _db.Bills.Where(b => b.Id == billId).Select(b => new { b.Id, b.Code, b.UserId }), cancellationToken);
        if (bill is null) throw new ResourceNotFoundException($"Bill '{billId}' was not found.");
        if (bill.UserId != callerId)
            throw new ForbiddenAccessException("Only the owner of the bill can view its payment history.");

        return await _executor.ToListAsync(
            _db.PaymentTransactions.Where(t => t.BillId == bill.Id)
                .OrderByDescending(t => t.ProcessedAtUtc)
                .Select(t => new PaymentTransactionDto(
                    t.Id, t.BillId, bill.Code, t.UserId, t.ReferenceNumber,
                    t.BillAmount, t.LateFee, t.Amount, t.MethodLabel, t.Status,
                    t.FailureReason, t.ProcessedAtUtc)), cancellationToken);
    }

    public async Task<IReadOnlyList<PaymentTransactionDto>> GetUserPaymentsAsync(
        CancellationToken cancellationToken = default)
    {
        var callerId = RequireAuthenticatedUserId();
        return await _executor.ToListAsync(
            _db.PaymentTransactions.Where(t => t.UserId == callerId)
                .OrderByDescending(t => t.ProcessedAtUtc)
                .Select(t => new PaymentTransactionDto(
                    t.Id, t.BillId, t.Bill.Code, t.UserId, t.ReferenceNumber,
                    t.BillAmount, t.LateFee, t.Amount, t.MethodLabel, t.Status,
                    t.FailureReason, t.ProcessedAtUtc)), cancellationToken);
    }

    public async Task<PaymentTransactionDto?> GetPaymentForReceiptAsync(
        Guid transactionId,
        CancellationToken cancellationToken = default)
    {
        var callerId = RequireAuthenticatedUserId();
        if (transactionId == Guid.Empty) return null;
        return await _executor.FirstOrDefaultAsync(
            _db.PaymentTransactions
                .Where(t => t.Id == transactionId && t.UserId == callerId && t.Status == PaymentStatus.Succeeded)
                .Select(t => new PaymentTransactionDto(
                    t.Id, t.BillId, t.Bill.Code, t.UserId, t.ReferenceNumber,
                    t.BillAmount, t.LateFee, t.Amount, t.MethodLabel, t.Status,
                    t.FailureReason, t.ProcessedAtUtc)), cancellationToken);
    }

    private async Task<RazorpayPaymentResultDto> CompleteSuccessAsync(
        PaymentTransaction transaction,
        RazorpayPaymentDetails payment,
        CancellationToken cancellationToken)
    {
        var bill = await _executor.FirstOrDefaultAsync(_db.Bills.Where(b => b.Id == transaction.BillId), cancellationToken)
            ?? throw new ResourceNotFoundException($"Bill '{transaction.BillId}' was not found.");

        await _db.ExecuteInTransactionAsync(async ct =>
        {
            var alreadyPaid = await _executor.AnyAsync(
                _db.PaymentTransactions.Where(t => t.BillId == bill.Id && t.Id != transaction.Id && t.Status == PaymentStatus.Succeeded), ct);
            if (alreadyPaid) throw new DomainValidationException("A successful payment has already been recorded for this bill.");

            transaction.GatewayPaymentId = payment.PaymentId;
            transaction.ReferenceNumber = payment.PaymentId;
            transaction.MethodLabel = FormatMethod(payment.Method);
            transaction.Status = PaymentStatus.Succeeded;
            transaction.FailureReason = null;
            transaction.ProcessedAtUtc = PaymentTime(payment);
            _db.UpdateEntity(transaction);
            bill.MarkAsPaid(DateOnly.FromDateTime(transaction.ProcessedAtUtc.UtcDateTime));
            _db.UpdateEntity(bill);

            var details = $"Razorpay payment {payment.PaymentId} ({transaction.MethodLabel}) succeeded for bill {bill.Code} (bill {transaction.BillAmount:F2}, late fee {transaction.LateFee:F2}, total {transaction.Amount:F2}).";
            _db.AddEntity(AuditLogFactory.Create(_currentUser, "RazorpayPaymentSucceeded", "PaymentTransaction", payment.PaymentId, details));
            var notificationCode = (await _db.AllocateDisplayCodesAsync("N", 4, 1, ct))[0];
            _db.AddEntity(new Notification(Guid.NewGuid())
            {
                Code = notificationCode,
                UserId = transaction.UserId,
                Type = NotificationType.PaymentReceived,
                EventName = NotificationEvent.PaymentSucceeded.ToString(),
                ReferenceType = "Payment",
                ReferenceId = transaction.Id,
                Title = "Payment received",
                Message = $"Payment of INR {transaction.Amount:F2} for bill {bill.Code} succeeded. Razorpay payment: {payment.PaymentId}.",
                IsRead = false
            });
            await _db.SaveChangesAsync(ct);
        }, cancellationToken);

        if (_notifications is not null)
        {
            await _notifications.NotifyAsync(new NotificationRequest(
                transaction.UserId,
                NotificationEvent.PaymentSucceeded,
                "Payment",
                transaction.Id,
                "Payment received",
                $"Payment of INR {transaction.Amount:F2} succeeded. Transaction ID: {payment.PaymentId}."), cancellationToken);
        }

        return CreateResult(transaction, bill);
    }

    private async Task<RazorpayPaymentResultDto> CompleteFailureAsync(
        PaymentTransaction transaction,
        RazorpayPaymentDetails payment,
        string reason,
        CancellationToken cancellationToken)
    {
        var bill = await _executor.FirstOrDefaultAsync(_db.Bills.Where(b => b.Id == transaction.BillId), cancellationToken)
            ?? throw new ResourceNotFoundException($"Bill '{transaction.BillId}' was not found.");

        await _db.ExecuteInTransactionAsync(async ct =>
        {
            transaction.GatewayPaymentId = payment.PaymentId;
            transaction.ReferenceNumber = payment.PaymentId;
            transaction.MethodLabel = FormatMethod(payment.Method);
            transaction.Status = PaymentStatus.Failed;
            transaction.FailureReason = reason.Length > 250 ? reason[..250] : reason;
            transaction.ProcessedAtUtc = PaymentTime(payment);
            _db.UpdateEntity(transaction);
            _db.AddEntity(AuditLogFactory.Create(
                _currentUser,
                "RazorpayPaymentFailed",
                "PaymentTransaction",
                payment.PaymentId,
                $"Razorpay payment {payment.PaymentId} ({transaction.MethodLabel}) failed for bill {bill.Code}: {transaction.FailureReason}",
                AuditLogStatus.Failed));
            await _db.SaveChangesAsync(ct);
        }, cancellationToken);

        return CreateResult(transaction, bill);
    }

    private async Task<PaymentTransaction> FindOwnedOrderAsync(
        string orderId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(orderId)) throw new DomainValidationException("Razorpay order ID is required.");
        return await _executor.FirstOrDefaultAsync(
                   _db.PaymentTransactions.Where(t => t.GatewayOrderId == orderId && t.UserId == userId), cancellationToken)
               ?? throw new ResourceNotFoundException("Razorpay payment order was not found.");
    }

    private static void ValidatePaymentMatchesOrder(PaymentTransaction transaction, RazorpayPaymentDetails payment)
    {
        var expectedPaise = decimal.ToInt64(decimal.Round(transaction.Amount * 100m, 0, MidpointRounding.AwayFromZero));
        if (payment.OrderId != transaction.GatewayOrderId ||
            payment.AmountPaise != expectedPaise ||
            !string.Equals(payment.Currency, "INR", StringComparison.OrdinalIgnoreCase))
            throw new ForbiddenAccessException("Razorpay payment details did not match this bill payment order.");
    }

    private static DateTimeOffset PaymentTime(RazorpayPaymentDetails payment) =>
        payment.CreatedAtUnix > 0 ? DateTimeOffset.FromUnixTimeSeconds(payment.CreatedAtUnix) : DateTimeOffset.UtcNow;

    private static string FormatMethod(string method) => method.Trim().ToLowerInvariant() switch
    {
        "upi" => "UPI",
        "card" => "Card",
        "netbanking" => "Net Banking",
        "wallet" => "Wallet",
        "emi" => "EMI",
        _ => "Razorpay Checkout"
    };

    private RazorpayCheckoutOrderDto ToCheckoutOrder(PaymentTransaction transaction, Bill bill) =>
        new(
            transaction.Id,
            transaction.GatewayOrderId!,
            _razorpayGateway.KeyId,
            decimal.ToInt64(decimal.Round(transaction.Amount * 100m, 0, MidpointRounding.AwayFromZero)),
            "INR",
            bill.Code,
            $"Electricity bill {bill.Code}");

    private RazorpayCheckoutOrderDto ReuseCheckoutOrder(PaymentTransaction transaction, Bill bill, decimal lateFee)
    {
        EnsureCurrentCheckoutAmount(transaction, bill, lateFee);
        return ToCheckoutOrder(transaction, bill);
    }

    private static void EnsureCurrentCheckoutAmount(PaymentTransaction transaction, Bill bill, decimal lateFee)
    {
        if (transaction.LateFee != lateFee || transaction.Amount != bill.Amount + lateFee)
            throw new DomainValidationException("The existing checkout amount is outdated. Contact support to resolve the open payment before retrying.");
    }

    private static PaymentTransactionDto ToDto(PaymentTransaction transaction, string billCode) =>
        new(
            transaction.Id,
            transaction.BillId,
            billCode,
            transaction.UserId,
            transaction.ReferenceNumber,
            transaction.BillAmount,
            transaction.LateFee,
            transaction.Amount,
            transaction.MethodLabel,
            transaction.Status,
            transaction.FailureReason,
            transaction.ProcessedAtUtc);

    private static RazorpayPaymentResultDto CreateResult(PaymentTransaction transaction, Bill bill) =>
        new(ToDto(transaction, bill.Code), bill.Id, bill.Code, bill.Status, bill.PaidDate);

    private async Task<RazorpayPaymentResultDto> CreateResultAsync(
        PaymentTransaction transaction,
        CancellationToken cancellationToken)
    {
        var bill = await _executor.FirstOrDefaultAsync(_db.Bills.Where(b => b.Id == transaction.BillId), cancellationToken)
            ?? throw new ResourceNotFoundException($"Bill '{transaction.BillId}' was not found.");
        return CreateResult(transaction, bill);
    }

    private Guid RequireAuthenticatedUserId()
    {
        if (!_currentUser.IsAuthenticated || _currentUser.UserId is not Guid userId || userId == Guid.Empty)
            throw new ForbiddenAccessException("Authentication is required to access payment operations.");
        return userId;
    }
}
