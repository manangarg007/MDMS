namespace MDMS.Domain.Configuration;

/// <summary>
/// Configuration options for fixed per-kWh billing calculation.
/// </summary>
public sealed class BillingTariffOptions
{
    public const string SectionName = "Billing";
    public const decimal DefaultFixedRatePerKwh = 5.00m;
    public const int DefaultDueDays = 14;

    public decimal FixedRatePerKwh { get; set; } = DefaultFixedRatePerKwh;
    public int DueDays { get; set; } = DefaultDueDays;
    public string Currency { get; set; } = "INR";
}
