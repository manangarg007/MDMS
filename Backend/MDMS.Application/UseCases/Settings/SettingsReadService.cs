using MDMS.Application.Common.Interfaces;
using MDMS.Application.DTOs;

namespace MDMS.Application.UseCases.Settings;

public sealed class SettingsReadService : ISettingsReadService
{
    private readonly IApplicationDbContext _db;
    private readonly IAsyncQueryableExecutor _executor;

    public SettingsReadService(IApplicationDbContext db, IAsyncQueryableExecutor executor)
    {
        _db = db;
        _executor = executor;
    }

    public Task<ZoneSettingsDto?> GetZoneSettingsAsync(Guid zoneId, CancellationToken cancellationToken = default) =>
        _executor.FirstOrDefaultAsync(_db.ZoneSettings
            .Where(s => s.ZoneId == zoneId)
            .Select(s => new ZoneSettingsDto(
                s.Id, s.ZoneId, s.Zone.Name, s.HighConsumptionThreshold, s.LowConsumptionThreshold,
                s.LowVoltageThreshold, s.HighVoltageThreshold, s.TamperAlertsEnabled,
                s.AbnormalFrequencyMinutes, s.InactiveMeterHours, s.EmailNotifications, s.SmsNotifications, s.ConcurrencyToken,
                s.AbnormalFrequencyMinReadings, s.AbnormalFrequencyMaxReadings)),
            cancellationToken);

    public Task<EnterpriseSettingsDto?> GetEnterpriseSettingsAsync(CancellationToken cancellationToken = default) =>
        _executor.FirstOrDefaultAsync(_db.EnterpriseSettings
            .OrderBy(s => s.Id)
            .Select(s => new EnterpriseSettingsDto(
                s.Id, s.DataRetentionDays, s.AutoLogoutMinutes, s.AuditLogRetentionDays,
                s.Timezone, s.DefaultLanguage, s.Currency, s.DefaultEmailNotifications, s.DefaultSmsNotifications, s.ConcurrencyToken)),
            cancellationToken);

    public async Task<UserProfileDto?> GetUserProfileAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await _executor.FirstOrDefaultAsync(_db.Users
            .Where(u => u.Id == userId)
            .Select(u => new
            {
                u.Id,
                u.Code,
                u.Name,
                u.Email,
                u.Phone,
                u.Role,
                ZoneName = u.Zone != null ? u.Zone.Name : null,
                EmailEnabled = u.NotificationPreference != null ? u.NotificationPreference.EmailEnabled : true,
                SmsEnabled = u.NotificationPreference != null && u.NotificationPreference.SmsEnabled
            }), cancellationToken);

        return user is null
            ? null
            : new UserProfileDto(
                user.Id, user.Code, user.Name, user.Email, user.Phone, user.Role.ToString(), user.ZoneName,
                new UserNotificationPreferenceDto(user.Id, user.EmailEnabled, user.SmsEnabled));
    }
}
