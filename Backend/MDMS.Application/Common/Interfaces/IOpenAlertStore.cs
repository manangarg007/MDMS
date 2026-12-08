using MDMS.Domain.Entities;

namespace MDMS.Application.Common.Interfaces;

public interface IOpenAlertStore
{
    Task<bool> TryInsertOpenAlertAsync(Alert alert, CancellationToken cancellationToken = default);
}
