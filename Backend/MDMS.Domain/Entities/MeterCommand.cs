using MDMS.Domain.Common;
using MDMS.Domain.Enums;

namespace MDMS.Domain.Entities;

/// <summary>
/// Represents an individual meter command belonging to a <see cref="Entities.BulkCommandRequest"/>.
/// </summary>
public sealed class MeterCommand : BaseEntity
{
    public MeterCommand()
    {
    }

    public MeterCommand(Guid id)
    {
        Id = id;
    }

    public Guid BulkCommandRequestId { get; set; }
    public Guid MeterId { get; set; }
    public MeterCommandType CommandType { get; set; }
    public MeterCommandStatus Status { get; set; } = MeterCommandStatus.Pending;
    public int AttemptCount { get; set; }
    public DateTimeOffset? QueuedAtUtc { get; set; }
    public DateTimeOffset? StartedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public string? ResultPayload { get; set; }
    public string? ErrorMessage { get; set; }

    public BulkCommandRequest BulkCommandRequest { get; set; } = null!;
    public Meter Meter { get; set; } = null!;
}
