using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;

namespace MDMS.Application.Common.Interfaces;

public interface IZoneReadService
{
    Task<PagedResult<ZoneDto>> GetZonesAsync(
        ZoneQueryParams query,
        CancellationToken cancellationToken = default);

    Task<ZoneDetailsDto?> GetZoneByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}
