using MDMS.Application.Common.Interfaces;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;

namespace MDMS.Worker.Commands;

public interface IMeterCommandStore
{
    Task<bool> ExecuteLockedAsync(
        MeterCommandMessage message, Func<CancellationToken, Task<bool>> action, CancellationToken cancellationToken);
    Task<MeterCommand?> FindAsync(Guid commandId, CancellationToken cancellationToken);
    Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken);
    void AddReading(Meter meter, MeterReading reading);
    Task<Dictionary<MeterCommandStatus, int>> CountOtherCommandsAsync(
        Guid requestId, Guid commandId, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
