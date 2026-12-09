using MDMS.Application.Common.Interfaces;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;
using Microsoft.Extensions.Options;

namespace MDMS.Worker.Commands;

public sealed class MeterCommandProcessor(
    IMeterCommandStore store,
    MeterCommandSimulator simulator,
    IAlertService alerts,
    IOptions<MeterCommandExecutionOptions> options,
    ILogger<MeterCommandProcessor> logger)
{
    public Task<bool> ProcessAsync(MeterCommandMessage message, CancellationToken cancellationToken) =>
        store.ExecuteLockedAsync(
            message, ct => ProcessLockedAsync(message, ct), cancellationToken);

    private async Task<bool> ProcessLockedAsync(MeterCommandMessage message, CancellationToken cancellationToken)
    {
        var command = await store.FindAsync(message.CommandId, cancellationToken);

        if (command is null || command.BulkCommandRequestId != message.BulkCommandRequestId ||
            command.MeterId != message.MeterId || command.CommandType != message.CommandType)
            return false;

        if (command.Status is MeterCommandStatus.Succeeded or MeterCommandStatus.Failed)
            return true;

        command.Status = MeterCommandStatus.Processing;
        command.QueuedAtUtc ??= message.QueuedAtUtc;
        command.StartedAtUtc ??= DateTimeOffset.UtcNow;
        command.BulkCommandRequest.Status = MeterCommandStatus.Processing;

        string? payload = null;
        MeterReading? reading = null;
        var error = command.ErrorMessage ?? "The command did not complete within the allowed attempts.";
        while (command.AttemptCount < options.Value.MaxAttempts)
        {
            command.AttemptCount++;
            await store.SaveChangesAsync(cancellationToken);

            try
            {
                if (command.BulkCommandRequest.ZoneId is Guid requestedZoneId && command.Meter.ZoneId != requestedZoneId)
                {
                    error = "The meter is no longer in the command's assigned zone.";
                }
                else
                {
                    (payload, error, reading) = await simulator.ExecuteAsync(command.CommandType, command.Meter, cancellationToken);
                }
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning(exception, "Meter command {CommandId} attempt {Attempt} failed.",
                    command.Id, command.AttemptCount);
                error = "The simulated command failed.";
            }

            if (error is null)
                break;

            command.ErrorMessage = error;
        }

        await store.ExecuteInTransactionAsync(async ct =>
        {
            if (reading is not null)
            {
                // Alert insertion saves through the shared context. Stage the reading and final status after it returns.
                await alerts.CreateHighConsumptionAlertAsync(command.MeterId, reading.Consumption, ct);
                store.AddReading(command.Meter, reading);
            }
            command.Status = error is null ? MeterCommandStatus.Succeeded : MeterCommandStatus.Failed;
            command.ResultPayload = payload;
            command.ErrorMessage = error;
            command.CompletedAtUtc = DateTimeOffset.UtcNow;

            await UpdateSummaryAsync(command, ct);
            await store.SaveChangesAsync(ct);
        }, cancellationToken);
        return true;
    }

    private async Task UpdateSummaryAsync(MeterCommand command, CancellationToken cancellationToken)
    {
        var request = command.BulkCommandRequest;
        var counts = await store.CountOtherCommandsAsync(request.Id, command.Id, cancellationToken);

        counts[command.Status] = counts.GetValueOrDefault(command.Status) + 1;
        request.SucceededCount = counts.GetValueOrDefault(MeterCommandStatus.Succeeded);
        request.FailedCount = counts.GetValueOrDefault(MeterCommandStatus.Failed);

        if (request.SucceededCount + request.FailedCount == request.TotalCount)
        {
            request.Status = request.FailedCount == 0 ? MeterCommandStatus.Succeeded : MeterCommandStatus.Failed;
            request.CompletedAtUtc = command.CompletedAtUtc;
            request.ErrorMessage = request.FailedCount == 0 ? null : "One or more meter commands failed.";
        }
    }
}
