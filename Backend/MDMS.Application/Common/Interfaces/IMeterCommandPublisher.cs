using MDMS.Domain.Enums;

namespace MDMS.Application.Common.Interfaces;

public sealed record MeterCommandMessage(
    Guid CommandId,
    Guid BulkCommandRequestId,
    Guid MeterId,
    MeterCommandType CommandType,
    DateTimeOffset QueuedAtUtc);

public interface IMeterCommandPublisher
{
    Task PublishAsync(
        MeterCommandMessage message,
        CancellationToken cancellationToken = default);

    Task PublishBatchAsync(
        IReadOnlyList<MeterCommandMessage> messages,
        CancellationToken cancellationToken = default);
}
