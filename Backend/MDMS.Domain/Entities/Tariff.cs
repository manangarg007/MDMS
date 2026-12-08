using MDMS.Domain.Common;

namespace MDMS.Domain.Entities;

/// <summary>
/// Fixed per-kWh tariff record used by billing calculation.
/// </summary>
public sealed class Tariff : BaseEntity
{
    public Tariff()
    {
    }

    public Tariff(Guid id)
    {
        Id = id;
    }

    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = "Standard Fixed Tariff";
    public decimal RatePerKwh { get; set; } = 5.00m;
    public string Currency { get; set; } = "INR";
    public bool IsActive { get; set; } = true;
    public DateTimeOffset EffectiveFromUtc { get; set; } = DateTimeOffset.UtcNow;
}
