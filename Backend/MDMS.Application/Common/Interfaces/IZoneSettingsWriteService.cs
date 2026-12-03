using MDMS.Application.DTOs;

namespace MDMS.Application.Common.Interfaces;

public interface IZoneSettingsWriteService
{
    Task<ZoneSettingsDto> UpdateAsync(Guid zoneId, UpdateZoneSettingsRequest dto, CancellationToken cancellationToken = default);
}
