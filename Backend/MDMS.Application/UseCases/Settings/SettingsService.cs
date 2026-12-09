using MDMS.Application.Common.Audit;
using MDMS.Application.Common.Exceptions;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Security;
using MDMS.Application.DTOs;
using MDMS.Domain.Common;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;

namespace MDMS.Application.UseCases.Settings;

public sealed class SettingsService : ISettingsService
{
    private readonly IApplicationDbContext _db;
    private readonly IAsyncQueryableExecutor _executor;
    private readonly ICurrentUser _currentUser;
    private readonly IUserPreferenceStore _preferences;

    public SettingsService(
        IApplicationDbContext db,
        IAsyncQueryableExecutor executor,
        ICurrentUser currentUser,
        IUserPreferenceStore preferences)
    {
        _db = db;
        _executor = executor;
        _currentUser = currentUser;
        _preferences = preferences;
    }

    public async Task<UserPreferencesDto> GetMyPreferencesAsync(CancellationToken cancellationToken = default)
    {
        var userId = GetSignedInUserId();
        return await _preferences.GetAsync(userId, cancellationToken)
            ?? throw new ResourceNotFoundException("The signed-in account was not found.");
    }

    public async Task<UserPreferencesDto> UpdateMyPreferencesAsync(
        UpdateUserPreferencesRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = GetSignedInUserId();
        var errors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

        if (request.Language is not null and not ("en" or "hi"))
            errors["language"] = ["Language must be 'en' or 'hi'."];
        if (request.Theme is not null and not ("light" or "dark"))
            errors["theme"] = ["Theme must be 'light' or 'dark'."];
        if (request.Language is null && request.Theme is null)
            errors["preferences"] = ["Provide a language or theme to update."];

        if (errors.Count > 0)
            throw new DomainValidationException("Invalid user preferences.", errors);

        return await _preferences.UpdateAsync(userId, request, cancellationToken)
            ?? throw new ResourceNotFoundException("The signed-in account was not found.");
    }

    private Guid GetSignedInUserId()
    {
        if (!_currentUser.IsAuthenticated || _currentUser.UserId is not Guid userId || userId == Guid.Empty)
            throw new ForbiddenAccessException("A signed-in account is required.");

        return userId;
    }

    public async Task<ZoneSettingsDto> UpdateZoneSettingsAsync(
        Guid zoneId,
        UpdateZoneSettingsRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUser.IsAuthenticated ||
            (_currentUser.Role != UserRole.ZoneAdmin && _currentUser.Role != UserRole.EnterpriseAdmin))
        {
            throw new ForbiddenAccessException("Only Zone or Enterprise administrators can update zone settings.");
        }

        if (_currentUser.Role == UserRole.ZoneAdmin &&
            (!_currentUser.ZoneId.HasValue || _currentUser.ZoneId.Value != zoneId))
        {
            throw new ForbiddenAccessException("Zone administrators can only update settings for their assigned zone.");
        }

        var zone = await _executor.FirstOrDefaultAsync(
            _db.Zones.Where(z => z.Id == zoneId),
            cancellationToken);

        if (zone is null)
        {
            throw new ResourceNotFoundException($"Zone '{zoneId}' was not found.");
        }

        var existing = await _executor.FirstOrDefaultAsync(
            _db.ZoneSettings.Where(s => s.ZoneId == zoneId),
            cancellationToken);
        ValidateZoneSettings(request, existing);

        if (existing is null)
        {
            existing = new ZoneSettings(Guid.NewGuid())
            {
                ZoneId = zoneId
            };
            ApplyZoneSettings(existing, request);
            _db.AddEntity(existing);
        }
        else
        {
            ConcurrencyGuard.EnsureCurrent(existing.ConcurrencyToken, request.ConcurrencyToken, "Zone settings");
            ApplyZoneSettings(existing, request);
            _db.UpdateEntity(existing);
        }

        var auditLog = AuditLogFactory.Create(
            _currentUser,
            "UpdateZoneSettings",
            "ZoneSettings",
            zone.Code,
            $"Updated alert thresholds and notification defaults for zone {zone.Name} ({zone.Code}).");

        _db.AddEntity(auditLog);
        await _db.SaveChangesAsync(cancellationToken);

        return new ZoneSettingsDto(
            existing.Id,
            existing.ZoneId,
            zone.Name,
            existing.HighConsumptionThreshold,
            existing.LowConsumptionThreshold,
            existing.LowVoltageThreshold,
            existing.HighVoltageThreshold,
            existing.TamperAlertsEnabled,
            existing.AbnormalFrequencyMinutes,
            existing.InactiveMeterHours,
            existing.EmailNotifications,
            existing.SmsNotifications,
            existing.ConcurrencyToken,
            existing.AbnormalFrequencyMinReadings,
            existing.AbnormalFrequencyMaxReadings);
    }

    public async Task<EnterpriseSettingsDto> UpdateEnterpriseSettingsAsync(
        UpdateEnterpriseSettingsRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.Role != UserRole.EnterpriseAdmin)
        {
            throw new ForbiddenAccessException("Only Enterprise administrators can update enterprise settings.");
        }

        ValidateEnterpriseSettings(request);

        var existing = await _executor.FirstOrDefaultAsync(
            _db.EnterpriseSettings.OrderBy(s => s.Id),
            cancellationToken);

        if (existing is null)
        {
            existing = new EnterpriseSettings(Guid.NewGuid());
            ApplyEnterpriseSettings(existing, request);
            _db.AddEntity(existing);
        }
        else
        {
            ConcurrencyGuard.EnsureCurrent(existing.ConcurrencyToken, request.ConcurrencyToken, "Enterprise settings");
            ApplyEnterpriseSettings(existing, request);
            _db.UpdateEntity(existing);
        }

        var auditLog = AuditLogFactory.Create(
            _currentUser,
            "UpdateEnterpriseSettings",
            "EnterpriseSettings",
            existing.Id.ToString(),
            $"Updated enterprise policies (auto-logout: {existing.AutoLogoutMinutes} min, language: {existing.DefaultLanguage}).");

        _db.AddEntity(auditLog);
        await _db.SaveChangesAsync(cancellationToken);

        return new EnterpriseSettingsDto(
            existing.Id,
            existing.DataRetentionDays,
            existing.AutoLogoutMinutes,
            existing.AuditLogRetentionDays,
            existing.Timezone,
            existing.DefaultLanguage,
            existing.Currency,
            existing.DefaultEmailNotifications,
            existing.DefaultSmsNotifications,
            existing.ConcurrencyToken);
    }

    public async Task<UserProfileDto> UpdateUserProfileAsync(
        Guid userId,
        UpdateUserProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureCanUpdateUser(userId);

        var user = await _executor.FirstOrDefaultAsync(
            _db.Users.Where(u => u.Id == userId),
            cancellationToken);

        if (user is null)
        {
            throw new ResourceNotFoundException($"User '{userId}' was not found.");
        }

        var errors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            errors["name"] = ["Name is required."];
        }
        else if (request.Name.Trim().Length > 150)
        {
            errors["name"] = ["Name must be 150 characters or fewer."];
        }

        var normalizedEmail = UserInputValidator.NormalizeEmail(request.Email);
        if (!UserInputValidator.IsValidEmail(normalizedEmail))
        {
            errors["email"] = ["Please provide a valid email address."];
        }
        else if (await _executor.AnyAsync(
            _db.Users.Where(u => u.Email.ToLower() == normalizedEmail && u.Id != user.Id),
            cancellationToken))
        {
            errors["email"] = [$"An account with email '{normalizedEmail}' already exists."];
        }

        if (!string.IsNullOrWhiteSpace(request.Phone) && request.Phone.Trim().Length > 32)
        {
            errors["phone"] = ["Phone number must be 32 characters or fewer."];
        }

        if (errors.Count > 0)
        {
            throw new DomainValidationException("Profile validation failed.", errors);
        }

        user.Name = request.Name.Trim();
        user.Email = normalizedEmail;
        user.Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();

        string? zoneName = null;
        if (user.ZoneId.HasValue)
        {
            var zoneId = user.ZoneId.Value;
            zoneName = await _executor.FirstOrDefaultAsync(
                _db.Zones.Where(z => z.Id == zoneId).Select(z => z.Name),
                cancellationToken);
        }

        var prefs = await _executor.FirstOrDefaultAsync(
            _db.UserNotificationPreferences.Where(p => p.UserId == user.Id),
            cancellationToken);

        var auditLog = AuditLogFactory.Create(
            _currentUser,
            "UpdateProfile",
            "User",
            user.Code,
            $"Updated profile for {user.Name} ({user.Email}).");

        _db.UpdateEntity(user);
        _db.AddEntity(auditLog);
        await _db.SaveChangesAsync(cancellationToken);

        return new UserProfileDto(
            user.Id,
            user.Code,
            user.Name,
            user.Email,
            user.Phone,
            user.Role.ToString(),
            zoneName,
            new UserNotificationPreferenceDto(
                user.Id,
                prefs?.EmailEnabled ?? true,
                prefs?.SmsEnabled ?? false));
    }

    public async Task<UserNotificationPreferenceDto> UpdateNotificationPreferencesAsync(
        Guid userId,
        UpdateNotificationPreferencesRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureCanUpdateUser(userId);

        var userExists = await _executor.AnyAsync(
            _db.Users.Where(u => u.Id == userId),
            cancellationToken);

        if (!userExists)
        {
            throw new ResourceNotFoundException($"User '{userId}' was not found.");
        }

        var prefs = await _executor.FirstOrDefaultAsync(
            _db.UserNotificationPreferences.Where(p => p.UserId == userId),
            cancellationToken);

        if (prefs is null)
        {
            prefs = new UserNotificationPreference(Guid.NewGuid())
            {
                UserId = userId,
                EmailEnabled = request.EmailEnabled,
                SmsEnabled = request.SmsEnabled
            };
            _db.AddEntity(prefs);
        }
        else
        {
            prefs.EmailEnabled = request.EmailEnabled;
            prefs.SmsEnabled = request.SmsEnabled;
            _db.UpdateEntity(prefs);
        }

        await _db.SaveChangesAsync(cancellationToken);
        return new UserNotificationPreferenceDto(userId, prefs.EmailEnabled, prefs.SmsEnabled);
    }

    private void EnsureCanUpdateUser(Guid targetUserId)
    {
        if (!_currentUser.IsAuthenticated)
        {
            throw new ForbiddenAccessException("Authentication is required.");
        }

        if (_currentUser.Role != UserRole.EnterpriseAdmin && _currentUser.UserId != targetUserId)
        {
            throw new ForbiddenAccessException("You can only update your own profile and notification preferences.");
        }
    }

    private static void ValidateZoneSettings(UpdateZoneSettingsRequest request, ZoneSettings? existing)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

        if (request.HighConsumptionThreshold <= 0m)
        {
            errors["highConsumptionThreshold"] = ["High consumption threshold must be greater than 0."];
        }

        if (request.LowConsumptionThreshold < 0m)
        {
            errors["lowConsumptionThreshold"] = ["Low consumption threshold cannot be negative."];
        }

        if (request.LowConsumptionThreshold >= request.HighConsumptionThreshold)
        {
            errors["lowConsumptionThreshold"] = ["Low consumption threshold must be less than high consumption threshold."];
        }

        if (request.LowVoltageThreshold.HasValue && request.LowVoltageThreshold.Value <= 0m)
        {
            errors["lowVoltageThreshold"] = ["Low voltage threshold must be greater than 0."];
        }

        if (request.HighVoltageThreshold.HasValue && request.HighVoltageThreshold.Value <= 0m)
        {
            errors["highVoltageThreshold"] = ["High voltage threshold must be greater than 0."];
        }

        if (request.LowVoltageThreshold.HasValue &&
            request.HighVoltageThreshold.HasValue &&
            request.LowVoltageThreshold.Value >= request.HighVoltageThreshold.Value)
        {
            errors["lowVoltageThreshold"] = ["Low voltage threshold must be less than high voltage threshold."];
        }

        if (request.AbnormalFrequencyMinutes is < 1 or > 1440)
        {
            errors["abnormalFrequencyMinutes"] = ["Abnormal frequency minutes must be between 1 and 1440."];
        }

        var minimumReadings = request.AbnormalFrequencyMinReadings ?? existing?.AbnormalFrequencyMinReadings
            ?? ZoneSettings.DefaultAbnormalFrequencyMinReadings;
        var maximumReadings = request.AbnormalFrequencyMaxReadings ?? existing?.AbnormalFrequencyMaxReadings
            ?? ZoneSettings.DefaultAbnormalFrequencyMaxReadings;
        if (minimumReadings < 0 || minimumReadings > maximumReadings)
            errors["abnormalFrequencyMinReadings"] = ["Minimum readings must be between zero and the maximum."];
        if (maximumReadings is < 1 or > 10000)
            errors["abnormalFrequencyMaxReadings"] = ["Maximum readings must be between 1 and 10000."];

        if (request.InactiveMeterHours is < 1 or > 720)
        {
            errors["inactiveMeterHours"] = ["Inactive meter hours must be between 1 and 720."];
        }

        if (errors.Count > 0)
        {
            throw new DomainValidationException("Zone settings validation failed.", errors);
        }
    }

    private static void ValidateEnterpriseSettings(UpdateEnterpriseSettingsRequest request)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

        if (request.DataRetentionDays is < 30 or > 3650)
        {
            errors["dataRetentionDays"] = ["Data retention days must be between 30 and 3650."];
        }

        if (request.AutoLogoutMinutes is < 1 or > 1440)
        {
            errors["autoLogoutMinutes"] = ["Auto logout minutes must be between 1 and 1440."];
        }

        if (request.AuditLogRetentionDays is < 30 or > 3650)
        {
            errors["auditLogRetentionDays"] = ["Audit log retention days must be between 30 and 3650."];
        }

        if (string.IsNullOrWhiteSpace(request.Timezone) || request.Timezone.Trim().Length > 64)
        {
            errors["timezone"] = ["Timezone is required and must be 64 characters or fewer."];
        }

        if (string.IsNullOrWhiteSpace(request.DefaultLanguage) || request.DefaultLanguage.Trim().Length > 16)
        {
            errors["defaultLanguage"] = ["Default language is required and must be 16 characters or fewer."];
        }

        if (string.IsNullOrWhiteSpace(request.Currency) || request.Currency.Trim().Length > 16)
        {
            errors["currency"] = ["Currency is required and must be 16 characters or fewer."];
        }

        if (errors.Count > 0)
        {
            throw new DomainValidationException("Enterprise settings validation failed.", errors);
        }
    }

    private static void ApplyZoneSettings(ZoneSettings target, UpdateZoneSettingsRequest request)
    {
        target.HighConsumptionThreshold = request.HighConsumptionThreshold;
        target.LowConsumptionThreshold = request.LowConsumptionThreshold;
        target.LowVoltageThreshold = request.LowVoltageThreshold;
        target.HighVoltageThreshold = request.HighVoltageThreshold;
        target.TamperAlertsEnabled = request.TamperAlertsEnabled;
        target.AbnormalFrequencyMinutes = request.AbnormalFrequencyMinutes;
        target.AbnormalFrequencyMinReadings = request.AbnormalFrequencyMinReadings ?? target.AbnormalFrequencyMinReadings;
        target.AbnormalFrequencyMaxReadings = request.AbnormalFrequencyMaxReadings ?? target.AbnormalFrequencyMaxReadings;
        target.InactiveMeterHours = request.InactiveMeterHours;
        target.EmailNotifications = request.EmailNotifications;
        target.SmsNotifications = request.SmsNotifications;
    }

    private static void ApplyEnterpriseSettings(EnterpriseSettings target, UpdateEnterpriseSettingsRequest request)
    {
        target.DataRetentionDays = request.DataRetentionDays;
        target.AutoLogoutMinutes = request.AutoLogoutMinutes;
        target.AuditLogRetentionDays = request.AuditLogRetentionDays;
        target.Timezone = request.Timezone.Trim();
        target.DefaultLanguage = request.DefaultLanguage.Trim();
        target.Currency = request.Currency.Trim().ToUpperInvariant();
        target.DefaultEmailNotifications = request.DefaultEmailNotifications;
        target.DefaultSmsNotifications = request.DefaultSmsNotifications;
    }
}
