using MDMS.Application.DTOs;

namespace MDMS.Application.Common.Interfaces;

public interface IZoneService
{
    Task<ZoneDto> CreateZoneAsync(
        CreateZoneRequest request,
        CancellationToken cancellationToken = default);

    Task<ZoneDto> UpdateZoneAsync(
        Guid id,
        UpdateZoneRequest request,
        CancellationToken cancellationToken = default);

    Task<ZoneDto> SetZoneStatusAsync(
        Guid id,
        SetZoneStatusRequest request,
        CancellationToken cancellationToken = default);

    Task<ZoneImpactDto> GetDeactivationImpactAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}
