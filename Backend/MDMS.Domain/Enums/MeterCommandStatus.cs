namespace MDMS.Domain.Enums;

/// <summary>
/// Execution lifecycle status for a bulk command request or individual meter command.
/// </summary>
public enum MeterCommandStatus
{
    Pending = 1,
    Queued = 2,
    Processing = 3,
    Succeeded = 4,
    Failed = 5
}
