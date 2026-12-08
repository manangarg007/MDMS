using MDMS.Domain.Common;
using MDMS.Domain.Enums;

namespace MDMS.Domain.Entities;

/// <summary>
/// Represents a batch request to execute a command across one or more smart meters.
/// </summary>
public sealed class BulkCommandRequest : BaseEntity
{
    public BulkCommandRequest()
    {
    }

    public BulkCommandRequest(Guid id)
    {
        Id = id;
    }

    public MeterCommandType CommandType { get; set; }
    public MeterCommandStatus Status { get; set; } = MeterCommandStatus.Pending;
    public Guid RequestedByUserId { get; set; }
    public Guid? ZoneId { get; set; }
    public int TotalCount { get; set; }
    public int SucceededCount { get; set; }
    public int FailedCount { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public string? ErrorMessage { get; set; }

    public User RequestedByUser { get; set; } = null!;
    public Zone? Zone { get; set; }
    public ICollection<MeterCommand> MeterCommands { get; set; } = new List<MeterCommand>();
}
