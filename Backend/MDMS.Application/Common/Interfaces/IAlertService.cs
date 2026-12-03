using MDMS.Application.DTOs;

namespace MDMS.Application.Common.Interfaces;

public interface IAlertService
{
    Task<AlertDto> SetAlertStatusAsync(
        Guid id,
        SetAlertStatusRequest request,
        CancellationToken cancellationToken = default);
}
