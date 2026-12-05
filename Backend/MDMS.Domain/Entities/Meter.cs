using MDMS.Domain.Common;
using MDMS.Domain.Enums;

namespace MDMS.Domain.Entities;

/// <summary>
/// Smart meter entity. Domain rule: every meter belongs to exactly one owner and one zone.
/// </summary>
public sealed class Meter : BaseEntity, IConcurrencyTracked
{
    public Meter()
    {
    }

    public Meter(Guid id)
    {
        Id = id;
    }

    public Guid ConcurrencyToken { get; set; }
    public string Code { get; set; } = string.Empty;
    public string MeterNumber { get; set; } = string.Empty;
    public Guid OwnerId { get; set; }
    public Guid ZoneId { get; set; }
    public string Address { get; set; } = string.Empty;
    public MeterStatus Status { get; set; } = MeterStatus.Active;
    public decimal LastReading { get; set; }
    public DateTimeOffset? LastReadingAtUtc { get; set; }
    public DateOnly InstalledDate { get; set; }
    public TariffCategory TariffCategory { get; set; } = TariffCategory.Residential;

    public User Owner { get; set; } = null!;
    public Zone Zone { get; set; } = null!;
    public ICollection<MeterReading> Readings { get; set; } = new List<MeterReading>();
    public ICollection<Bill> Bills { get; set; } = new List<Bill>();
    public ICollection<Alert> Alerts { get; set; } = new List<Alert>();
}
