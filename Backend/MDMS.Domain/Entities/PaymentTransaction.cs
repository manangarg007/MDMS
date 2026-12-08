using MDMS.Domain.Common;
using MDMS.Domain.Enums;

namespace MDMS.Domain.Entities;

/// <summary>
/// Persisted record of a simulated (mock) payment attempt against a bill.
/// </summary>
public sealed class PaymentTransaction : BaseEntity
{
    public PaymentTransaction()
    {
    }

    public PaymentTransaction(Guid id)
    {
        Id = id;
    }

    public Guid BillId { get; set; }
    public Guid UserId { get; set; }
    public string ReferenceNumber { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string MethodLabel { get; set; } = string.Empty;
    public PaymentStatus Status { get; set; }
    public string? FailureReason { get; set; }
    public DateTimeOffset ProcessedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public Bill Bill { get; set; } = null!;
    public User User { get; set; } = null!;
}
