using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;

namespace MDMS.Application.Common.Interfaces;

public interface IAlertReadService
{
    Task<PagedResult<AlertDto>> GetAlertsAsync(
        AlertQueryParams query,
        CancellationToken cancellationToken = default);

    Task<AlertDto?> GetAlertByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<AlertRollupDto> GetCriticalRollupAsync(
        Guid? zoneId = null,
        CancellationToken cancellationToken = default);
}
