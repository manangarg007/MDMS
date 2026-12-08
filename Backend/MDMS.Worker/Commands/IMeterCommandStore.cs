using MDMS.Domain.Entities;
using MDMS.Domain.Enums;

namespace MDMS.Worker.Commands;

public interface IMeterCommandStore
{
    Task<bool> ExecuteLockedAsync(Guid requestId, Func<CancellationToken, Task<bool>> action, CancellationToken cancellationToken);
    Task<MeterCommand?> FindAsync(Guid commandId, CancellationToken cancellationToken);
    Task<Dictionary<MeterCommandStatus, int>> CountOtherCommandsAsync(
        Guid requestId, Guid commandId, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
