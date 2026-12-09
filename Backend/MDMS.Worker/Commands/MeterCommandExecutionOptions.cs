using System.ComponentModel.DataAnnotations;

namespace MDMS.Worker.Commands;

public sealed class MeterCommandExecutionOptions
{
    public const string SectionName = "MeterCommandExecution";

    [Range(1, 10)]
    public int MaxAttempts { get; set; } = 3;

    [Range(typeof(decimal), "0.001", "1000000")]
    public decimal SimulatedConsumptionKwh { get; set; } = 0.1m;
}
