namespace MDMS.Domain.Enums;

/// <summary>
/// Supported remote command types for bulk meter operations.
/// </summary>
public enum MeterCommandType
{
    PingMeter = 1,
    RequestLatestReading = 2
}
