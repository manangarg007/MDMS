using MDMS.Domain.Enums;

namespace MDMS.Domain.Configuration;

public sealed class BillingTariffOptions
{
    public const string SectionName = "Billing";
    public int DueDayOfFollowingMonth { get; set; }
    public decimal LateFee { get; set; }
    public string Currency { get; set; } = "INR";
    public ProgressiveTariffOptions Progressive { get; set; } = new();

    public DateOnly GetDueDate(DateOnly billDate)
    {
        if (DueDayOfFollowingMonth is < 1 or > 28)
            throw new InvalidOperationException("Billing:DueDayOfFollowingMonth must be between 1 and 28.");

        return new DateOnly(billDate.Year, billDate.Month, DueDayOfFollowingMonth).AddMonths(1);
    }

    public decimal GetLateFee(BillStatus status, DateOnly dueDate, DateOnly today) =>
        status != BillStatus.Paid && today > dueDate ? LateFee : 0m;
}

public sealed class ProgressiveTariffOptions
{
    public decimal FirstSlabLimit { get; set; }
    public decimal SecondSlabLimit { get; set; }
    public decimal FirstSlabRate { get; set; }
    public decimal SecondSlabRate { get; set; }
    public decimal ThirdSlabRate { get; set; }
    public decimal FixedCharge { get; set; }
    public decimal TaxRate { get; set; }
}
