using System.ComponentModel.DataAnnotations;

namespace MDMS.Simulator;

internal sealed class SimulatorOptions
{
    [Range(10, 30)]
    public int IntervalMinSeconds { get; set; }

    [Range(10, 30)]
    public int IntervalMaxSeconds { get; set; }

    public Guid? SpikeMeter { get; set; }
    public Guid? SilenceMeter { get; set; }
}
