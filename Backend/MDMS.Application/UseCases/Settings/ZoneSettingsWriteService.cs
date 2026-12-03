using MDMS.Application.Common.Interfaces;
using MDMS.Application.DTOs;
using MDMS.Domain.Common;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;

namespace MDMS.Application.UseCases.Settings;

public sealed class ZoneSettingsWriteService : IZoneSettingsWriteService
{
    private readonly IApplicationDbContext _db;
    private readonly IAsyncQueryableExecutor _executor;
    private readonly ICurrentUser _currentUser;

    public ZoneSettingsWriteService(IApplicationDbContext db, IAsyncQueryableExecutor executor, ICurrentUser currentUser)
    {
        _db = db;
        _executor = executor;
        _currentUser = currentUser;
    }

    public async Task<ZoneSettingsDto> UpdateAsync(Guid zoneId, UpdateZoneSettingsRequest dto, CancellationToken cancellationToken = default)
    {
        if (zoneId == Guid.Empty) throw new DomainValidationException("Zone ID must be a non-empty GUID.");
        if (dto.HighConsumptionThreshold <= 0) throw new DomainValidationException("High consumption threshold must be greater than zero.");
        if (dto.LowConsumptionThreshold < 0 || dto.LowConsumptionThreshold > dto.HighConsumptionThreshold) throw new DomainValidationException("Low consumption threshold must be between 0 and high consumption threshold.");
        if (dto.AbnormalFrequencyMinutes < 1) throw new DomainValidationException("Abnormal frequency minutes must be at least 1.");
        if (dto.InactiveMeterHours < 1) throw new DomainValidationException("Inactive meter hours must be at least 1.");
        if (dto.LowVoltageThreshold.HasValue || dto.HighVoltageThreshold.HasValue)
        {
            if (!dto.LowVoltageThreshold.HasValue || !dto.HighVoltageThreshold.HasValue) throw new DomainValidationException("Both voltage thresholds must be provided together.");
            if (dto.LowVoltageThreshold.Value <= 0 || dto.HighVoltageThreshold.Value <= 0) throw new DomainValidationException("Voltage thresholds must be positive.");
            if (dto.LowVoltageThreshold.Value >= dto.HighVoltageThreshold.Value) throw new DomainValidationException("Low voltage threshold must be below high voltage threshold.");
        }

        var zoneIdCaller = _currentUser.ZoneId;
        if (_currentUser.Role == UserRole.ZoneAdmin)
        {
            if (!zoneIdCaller.HasValue || zoneIdCaller.Value != zoneId) throw new ForbiddenDomainException("Zone administrators can only update their own zone settings.");
        }

        var settings = await _executor.FirstOrDefaultAsync(_db.ZoneSettings.Where(s => s.ZoneId == zoneId), cancellationToken);
        if (settings is null) throw new EntityNotFoundException($"Settings for zone '{zoneId}' were not found.");

        settings.HighConsumptionThreshold = dto.HighConsumptionThreshold;
        settings.LowConsumptionThreshold = dto.LowConsumptionThreshold;
        settings.LowVoltageThreshold = dto.LowVoltageThreshold;
        settings.HighVoltageThreshold = dto.HighVoltageThreshold;
        settings.TamperAlertsEnabled = dto.TamperAlertsEnabled;
        settings.AbnormalFrequencyMinutes = dto.AbnormalFrequencyMinutes;
        settings.InactiveMeterHours = dto.InactiveMeterHours;
        settings.EmailNotifications = dto.EmailNotifications;
        settings.SmsNotifications = dto.SmsNotifications;

        var actorName = _currentUser.Role?.ToString() ?? "System";
        var auditLog = new AuditLog(Guid.NewGuid())
        {
            Code = $"AUD-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}",
            TimestampUtc = DateTimeOffset.UtcNow,
            UserId = _currentUser.UserId,
            UserName = actorName,
            Action = "UpdateZoneSettings",
            Resource = "ZoneSettings",
            ResourceId = settings.Id.ToString(),
            Status = AuditLogStatus.Success,
            Details = $"Updated zone settings for zone '{zoneId}'."
        };

        _db.UpdateEntity(settings);
        _db.AddEntity(auditLog);
        await _db.SaveChangesAsync(cancellationToken);

        var zoneName = await _executor.FirstOrDefaultAsync(_db.Zones.Where(z => z.Id == zoneId).Select(z => z.Name), cancellationToken);
        return new ZoneSettingsDto(settings.Id, settings.ZoneId, zoneName ?? string.Empty, settings.HighConsumptionThreshold, settings.LowConsumptionThreshold, settings.LowVoltageThreshold, settings.HighVoltageThreshold, settings.TamperAlertsEnabled, settings.AbnormalFrequencyMinutes, settings.InactiveMeterHours, settings.EmailNotifications, settings.SmsNotifications);
    }
}
