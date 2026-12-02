using MDMS.Application.DTOs;

namespace MDMS.Application.Common.Interfaces;

public interface ISettingsReadService
{
    Task<ZoneSettingsDto?> GetZoneSettingsAsync(
        Guid zoneId,
        CancellationToken cancellationToken = default);

    Task<EnterpriseSettingsDto?> GetEnterpriseSettingsAsync(
        CancellationToken cancellationToken = default);

    Task<UserProfileDto?> GetUserProfileAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
