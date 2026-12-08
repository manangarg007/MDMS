using MDMS.Application.Common.Interfaces;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;
using MDMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MDMS.Worker.Commands;

public sealed class MeterCommandProcessor(
    ApplicationDbContext db,
    MeterCommandSimulator simulator,
    IOptions<MeterCommandExecutionOptions> options,
    ILogger<MeterCommandProcessor> logger)
{
    public Task<bool> ProcessAsync(MeterCommandMessage message, CancellationToken cancellationToken) =>
        db.ExecuteWithBulkCommandLockAsync(
            message.BulkCommandRequestId, ct => ProcessLockedAsync(message, ct), cancellationToken);

    private async Task<bool> ProcessLockedAsync(MeterCommandMessage message, CancellationToken cancellationToken)
    {
        var command = await db.MeterCommands
            .Include(c => c.BulkCommandRequest)
            .Include(c => c.Meter)
            .SingleOrDefaultAsync(c => c.Id == message.CommandId, cancellationToken);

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
        var error = command.ErrorMessage ?? "The command did not complete within the allowed attempts.";
        while (command.AttemptCount < options.Value.MaxAttempts)
        {
            command.AttemptCount++;
            await db.SaveChangesAsync(cancellationToken);

            try
            {
                (payload, error) = await simulator.ExecuteAsync(command.CommandType, command.Meter, cancellationToken);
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

        command.Status = error is null ? MeterCommandStatus.Succeeded : MeterCommandStatus.Failed;
        command.ResultPayload = payload;
        command.ErrorMessage = error;
        command.CompletedAtUtc = DateTimeOffset.UtcNow;

        await UpdateSummaryAsync(command, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private async Task UpdateSummaryAsync(MeterCommand command, CancellationToken cancellationToken)
    {
        var request = command.BulkCommandRequest;
        var counts = await db.MeterCommands
            .Where(c => c.BulkCommandRequestId == request.Id && c.Id != command.Id)
            .GroupBy(c => c.Status)
            .Select(group => new { Status = group.Key, Count = group.Count() })
            .ToDictionaryAsync(group => group.Status, group => group.Count, cancellationToken);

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
