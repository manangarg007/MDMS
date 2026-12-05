using MDMS.Application.DTOs;

namespace MDMS.Application.Common.Interfaces;

public interface IZoneMarkerReadService
{
    Task<IReadOnlyList<ZoneMarkerDto>> GetMarkersAsync(CancellationToken cancellationToken = default);
}
