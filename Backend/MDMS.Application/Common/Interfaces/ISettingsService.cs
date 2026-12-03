using MDMS.Application.DTOs;

namespace MDMS.Application.Common.Interfaces;

public interface ISettingsService
{
    Task<ZoneSettingsDto> UpdateZoneSettingsAsync(
        Guid zoneId,
        UpdateZoneSettingsRequest request,
        CancellationToken cancellationToken = default);

    Task<EnterpriseSettingsDto> UpdateEnterpriseSettingsAsync(
        UpdateEnterpriseSettingsRequest request,
        CancellationToken cancellationToken = default);

    Task<UserProfileDto> UpdateUserProfileAsync(
        Guid userId,
        UpdateUserProfileRequest request,
        CancellationToken cancellationToken = default);

    Task<UserNotificationPreferenceDto> UpdateNotificationPreferencesAsync(
        Guid userId,
        UpdateNotificationPreferencesRequest request,
        CancellationToken cancellationToken = default);
}
