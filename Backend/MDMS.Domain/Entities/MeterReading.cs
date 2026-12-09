using MDMS.Domain.Common;

namespace MDMS.Domain.Entities;

public sealed class MeterReading : BaseEntity
{
    public const string LiveSimulationSource = "LiveSimulation";

    public MeterReading()
    {
    }

    public MeterReading(Guid id)
    {
        Id = id;
    }

    public Guid MeterId { get; set; }
    public decimal ReadingValue { get; set; }
    public decimal Consumption { get; set; }
    public DateTimeOffset ReadingTimestampUtc { get; set; }
    public string Source { get; set; } = "SmartMeter";
    public string? Notes { get; set; }

    public Meter Meter { get; set; } = null!;
}
