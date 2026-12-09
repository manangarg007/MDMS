using MDMS.Domain.Entities;
using MDMS.Domain.Enums;
using MDMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MDMS.Worker.Commands;

internal sealed class MeterCommandStore(ApplicationDbContext db) : IMeterCommandStore
{
    public Task<bool> ExecuteLockedAsync(
        Guid requestId, Func<CancellationToken, Task<bool>> action, CancellationToken cancellationToken) =>
        db.ExecuteWithBulkCommandLockAsync(requestId, action, cancellationToken);

    public Task<MeterCommand?> FindAsync(Guid commandId, CancellationToken cancellationToken) =>
        db.MeterCommands
            .Include(c => c.BulkCommandRequest)
            .Include(c => c.Meter)
            .SingleOrDefaultAsync(c => c.Id == commandId, cancellationToken);

    public Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken) =>
        db.ExecuteInTransactionAsync(action, cancellationToken);

    public void AddReading(MeterReading reading) => db.MeterReadings.Add(reading);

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
