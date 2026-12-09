using MDMS.Application.Common.Interfaces;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;
using MDMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MDMS.Worker.Commands;

internal sealed class MeterCommandStore(ApplicationDbContext db) : IMeterCommandStore
{
    public Task<bool> ExecuteLockedAsync(
        MeterCommandMessage message, Func<CancellationToken, Task<bool>> action, CancellationToken cancellationToken)
    {
        Task<bool> ExecuteInBatchAsync(CancellationToken ct) =>
            db.ExecuteWithBulkCommandLockAsync(message.BulkCommandRequestId, action, ct);

        return message.CommandType == MeterCommandType.RequestLatestReading
            ? db.ExecuteWithMeterReadingLockAsync(message.MeterId, ExecuteInBatchAsync, cancellationToken)
            : ExecuteInBatchAsync(cancellationToken);
    }

    public Task<MeterCommand?> FindAsync(Guid commandId, CancellationToken cancellationToken) =>
        db.MeterCommands
            .Include(c => c.BulkCommandRequest)
            .Include(c => c.Meter)
            .SingleOrDefaultAsync(c => c.Id == commandId, cancellationToken);

    public Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken) =>
        db.ExecuteInTransactionAsync(action, cancellationToken);

    public void AddReading(Meter meter, MeterReading reading) => db.AddMeterReading(meter, reading);

    public Task<Dictionary<MeterCommandStatus, int>> CountOtherCommandsAsync(
        Guid requestId, Guid commandId, CancellationToken cancellationToken) =>
        db.MeterCommands
            .Where(c => c.BulkCommandRequestId == requestId && c.Id != commandId)
            .GroupBy(c => c.Status)
            .Select(group => new { Status = group.Key, Count = group.Count() })
            .ToDictionaryAsync(group => group.Status, group => group.Count, cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        db.SaveChangesAsync(cancellationToken);
}
