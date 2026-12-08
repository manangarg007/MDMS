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
    Task<bool> PublishAsync(
        MeterCommandMessage message,
        CancellationToken cancellationToken = default);

    Task<bool> PublishBatchAsync(
        IReadOnlyList<MeterCommandMessage> messages,
        CancellationToken cancellationToken = default);
}
