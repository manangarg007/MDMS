using MDMS.Application.Common.Audit;
using MDMS.Application.Common.Exceptions;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.DTOs;
using MDMS.Domain.Common;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;

namespace MDMS.Application.UseCases.Payments;

public sealed class PaymentService : IPaymentService
{
    private static readonly IReadOnlyDictionary<string, string> AllowedMethodLabels =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["upi"] = "UPI",
            ["card"] = "Card",
            ["net banking"] = "Net Banking",
            ["netbanking"] = "Net Banking"
        };

    private readonly IApplicationDbContext _db;
    private readonly IAsyncQueryableExecutor _executor;
    private readonly ICurrentUser _currentUser;
    private readonly IDummyPaymentGateway _dummyPaymentGateway;

    public PaymentService(
        IApplicationDbContext db,
        IAsyncQueryableExecutor executor,
        ICurrentUser currentUser,
        IDummyPaymentGateway dummyPaymentGateway)
    {
        _db = db;
        _executor = executor;
        _currentUser = currentUser;
        _dummyPaymentGateway = dummyPaymentGateway;
    }

    public async Task<MockPaymentResultDto> AttemptMockPaymentAsync(
        Guid billId,
        AttemptMockPaymentRequest request,
        CancellationToken cancellationToken = default)
    {
        var callerId = RequireAuthenticatedUserId();

        if (billId == Guid.Empty)
        {
            throw new DomainValidationException(
                "Invalid bill identifier.",
                new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
                {
                    ["billId"] = ["Bill ID is required."]
                });
        }

        var methodLabel = ValidateAndNormalizeMethodLabel(request.MethodLabel);

        var bill = await _executor.FirstOrDefaultAsync(
            _db.Bills.Where(b => b.Id == billId),
            cancellationToken);

        if (bill is null)
        {
            throw new ResourceNotFoundException($"Bill '{billId}' was not found.");
        }

        if (bill.UserId != callerId)
        {
            throw new ForbiddenAccessException("Only the owner of the bill can initiate a payment.");
        }

        if (bill.Status == BillStatus.Paid)
        {
            throw new DomainValidationException(
                "This bill has already been paid.",
                new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
                {
                    ["billId"] = ["A successful payment cannot be repeated against an already paid bill."]
                });
        }

        var hasSucceededPayment = await _executor.AnyAsync(
            _db.PaymentTransactions.Where(t => t.BillId == bill.Id && t.Status == PaymentStatus.Succeeded),
            cancellationToken);

        if (hasSucceededPayment)
        {
            throw new DomainValidationException(
                "A successful payment has already been recorded for this bill.",
                new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
                {
                    ["billId"] = ["This bill already has a completed payment transaction."]
                });
        }

        var gatewayResult = await _dummyPaymentGateway.ProcessAsync(
            new DummyPaymentGatewayRequest(
                bill.Id,
                callerId,
                bill.Amount,
                methodLabel,
                request.SimulateFailure),
            cancellationToken);

        var transaction = new PaymentTransaction(Guid.NewGuid())
        {
            BillId = bill.Id,
            UserId = callerId,
            ReferenceNumber = gatewayResult.ReferenceNumber,
            Amount = bill.Amount,
            MethodLabel = methodLabel,
            Status = gatewayResult.Status,
            FailureReason = gatewayResult.FailureReason,
            ProcessedAtUtc = gatewayResult.ProcessedAtUtc
        };

        await _db.ExecuteInTransactionAsync(async ct =>
        {
            var alreadyPaidInTx = await _executor.AnyAsync(
                _db.PaymentTransactions.Where(t => t.BillId == bill.Id && t.Status == PaymentStatus.Succeeded),
                ct);
            if (alreadyPaidInTx)
            {
                throw new DomainValidationException(
                    "A successful payment has already been recorded for this bill.",
                    new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["billId"] = ["This bill already has a completed payment transaction."]
                    });
            }

            if (gatewayResult.Status == PaymentStatus.Succeeded)
            {
                bill.MarkAsPaid(DateOnly.FromDateTime(gatewayResult.ProcessedAtUtc.UtcDateTime));
                _db.UpdateEntity(bill);
            }

            var auditAction = gatewayResult.Status == PaymentStatus.Succeeded
                ? "MockPaymentSucceeded"
                : "MockPaymentFailed";
            var auditDetails = gatewayResult.Status == PaymentStatus.Succeeded
                ? $"Mock payment {transaction.ReferenceNumber} ({methodLabel}) succeeded for bill {bill.Code} ({bill.Amount:F2})."
                : $"Mock payment {transaction.ReferenceNumber} ({methodLabel}) failed for bill {bill.Code}: {gatewayResult.FailureReason}";

            var auditLog = AuditLogFactory.Create(
                _currentUser,
                auditAction,
                "PaymentTransaction",
                transaction.ReferenceNumber,
                auditDetails);

            _db.AddEntity(transaction);
            _db.AddEntity(auditLog);
            await _db.SaveChangesAsync(ct);
        }, cancellationToken);

        var transactionDto = new PaymentTransactionDto(
            transaction.Id,
            transaction.BillId,
            bill.Code,
            transaction.UserId,
            transaction.ReferenceNumber,
            transaction.Amount,
            transaction.MethodLabel,
            transaction.Status,
            transaction.FailureReason,
            transaction.ProcessedAtUtc);

        return new MockPaymentResultDto(
            transactionDto,
            bill.Id,
            bill.Code,
            bill.Status,
            bill.PaidDate);
    }

    public async Task<IReadOnlyList<PaymentTransactionDto>> GetBillPaymentsAsync(
        Guid billId,
        CancellationToken cancellationToken = default)
    {
        var callerId = RequireAuthenticatedUserId();

        if (billId == Guid.Empty)
        {
            throw new DomainValidationException(
                "Invalid bill identifier.",
                new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
                {
                    ["billId"] = ["Bill ID is required."]
                });
        }

        var bill = await _executor.FirstOrDefaultAsync(
            _db.Bills.Where(b => b.Id == billId).Select(b => new { b.Id, b.Code, b.UserId }),
            cancellationToken);

        if (bill is null)
        {
            throw new ResourceNotFoundException($"Bill '{billId}' was not found.");
        }

        if (bill.UserId != callerId)
        {
            throw new ForbiddenAccessException("Only the owner of the bill can view its payment history.");
        }

        return await _executor.ToListAsync(
            _db.PaymentTransactions
                .Where(t => t.BillId == bill.Id)
                .OrderByDescending(t => t.ProcessedAtUtc)
                .Select(t => new PaymentTransactionDto(
                    t.Id,
                    t.BillId,
                    bill.Code,
                    t.UserId,
                    t.ReferenceNumber,
                    t.Amount,
                    t.MethodLabel,
                    t.Status,
                    t.FailureReason,
                    t.ProcessedAtUtc)),
            cancellationToken);
    }

    public async Task<IReadOnlyList<PaymentTransactionDto>> GetUserPaymentsAsync(
        CancellationToken cancellationToken = default)
    {
        var callerId = RequireAuthenticatedUserId();

        return await _executor.ToListAsync(
            _db.PaymentTransactions
                .Where(t => t.UserId == callerId)
                .OrderByDescending(t => t.ProcessedAtUtc)
                .Select(t => new PaymentTransactionDto(
                    t.Id,
                    t.BillId,
                    t.Bill.Code,
                    t.UserId,
                    t.ReferenceNumber,
                    t.Amount,
                    t.MethodLabel,
                    t.Status,
                    t.FailureReason,
                    t.ProcessedAtUtc)),
            cancellationToken);
    }

    private Guid RequireAuthenticatedUserId()
    {
        if (!_currentUser.IsAuthenticated ||
            _currentUser.UserId is not Guid userId ||
            userId == Guid.Empty)
        {
            throw new ForbiddenAccessException("Authentication is required to access payment operations.");
        }

        return userId;
    }

    private static string ValidateAndNormalizeMethodLabel(string? methodLabel)
    {
        var trimmed = methodLabel?.Trim() ?? string.Empty;
        if (AllowedMethodLabels.TryGetValue(trimmed, out var canonical))
        {
            return canonical;
        }

        throw new DomainValidationException(
            "Invalid payment method.",
            new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
            {
                ["methodLabel"] = ["Payment method must be UPI, Card, or Net Banking."]
            });
    }
}
