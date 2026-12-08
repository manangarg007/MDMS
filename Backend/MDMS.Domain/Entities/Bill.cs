using MDMS.Domain.Common;
using MDMS.Domain.Enums;

namespace MDMS.Domain.Entities;

public sealed class Bill : BaseEntity
{
    public Bill()
    {
    }

    public Bill(Guid id)
    {
        Id = id;
    }

    public string Code { get; set; } = string.Empty;
    public Guid UserId { get; set; }
    public Guid MeterId { get; set; }
    public Guid? TariffId { get; set; }
    public string BillingMonth { get; set; } = string.Empty;
    public decimal OpeningReading { get; set; }
    public decimal ClosingReading { get; set; }
    public decimal Units { get; set; }
    public decimal TariffRatePerKwh { get; set; }
    public decimal Amount { get; set; }
    public string? TariffBreakdownJson { get; set; }
    public DateOnly GeneratedDate { get; set; }
    public DateOnly DueDate { get; set; }
    public DateOnly? PaidDate { get; set; }
    public BillStatus Status { get; set; } = BillStatus.Pending;

    public User User { get; set; } = null!;
    public Meter Meter { get; set; } = null!;
    public Tariff? Tariff { get; set; }
    public ICollection<BillDay> DailyBreakdowns { get; set; } = new List<BillDay>();
    public ICollection<PaymentTransaction> PaymentTransactions { get; set; } = new List<PaymentTransaction>();

    public bool IsUnpaid => Status is BillStatus.Pending or BillStatus.Overdue or BillStatus.Unpaid;

    public static decimal CalculateConsumption(decimal openingReading, decimal closingReading)
    {
        if (openingReading < 0m)
        {
            throw new DomainValidationException("Opening reading cannot be negative.");
        }

        if (closingReading < openingReading)
        {
            throw new DomainValidationException("Closing reading cannot be less than opening reading.");
        }

        return closingReading - openingReading;
    }

    public void MarkAsPaid(DateOnly paidDate)
    {
        if (Status == BillStatus.Paid)
        {
            throw new DomainValidationException("This bill has already been paid.");
        }

        Status = BillStatus.Paid;
        PaidDate = paidDate;
        UpdatedAtUtc = DateTimeOffset.UtcNow;
    }
}
