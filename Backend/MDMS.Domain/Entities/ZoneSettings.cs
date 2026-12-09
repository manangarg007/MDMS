using MDMS.Domain.Common;

namespace MDMS.Domain.Entities;

public sealed class ZoneSettings : BaseEntity, IConcurrencyTracked
{
    public const int DefaultAbnormalFrequencyMinReadings = 1;
    public const int DefaultAbnormalFrequencyMaxReadings = 100;

    public ZoneSettings()
    {
    }

    public ZoneSettings(Guid id)
    {
        Id = id;
    }

    public Guid ConcurrencyToken { get; set; }
    public Guid ZoneId { get; set; }
    public decimal HighConsumptionThreshold { get; set; }
    public decimal LowConsumptionThreshold { get; set; }
    public decimal? LowVoltageThreshold { get; set; }
    public decimal? HighVoltageThreshold { get; set; }
    public bool TamperAlertsEnabled { get; set; } = true;
    public int AbnormalFrequencyMinutes { get; set; } = 15;
    public int AbnormalFrequencyMinReadings { get; set; } = DefaultAbnormalFrequencyMinReadings;
    public int AbnormalFrequencyMaxReadings { get; set; } = DefaultAbnormalFrequencyMaxReadings;
    public int InactiveMeterHours { get; set; } = 24;
    public bool EmailNotifications { get; set; } = true;
    public bool SmsNotifications { get; set; }

    public Zone Zone { get; set; } = null!;
}
