using MDMS.Application.DTOs;
using MDMS.Domain.Entities;

namespace MDMS.Application.Common.Interfaces;

public interface IAlertService
{
    Task<Alert?> CreateHighConsumptionAlertAsync(
        Guid meterId,
        decimal consumption,
        CancellationToken cancellationToken = default);

    Task<AlertDto> SetAlertStatusAsync(
        Guid id,
        SetAlertStatusRequest request,
        CancellationToken cancellationToken = default);
}
