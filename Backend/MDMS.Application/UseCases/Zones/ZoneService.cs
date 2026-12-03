using MDMS.Application.Common.Audit;
using MDMS.Application.Common.Exceptions;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Security;
using MDMS.Application.DTOs;
using MDMS.Domain.Common;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;

namespace MDMS.Application.UseCases.Zones;

public sealed class ZoneService : IZoneService
{
    private readonly IApplicationDbContext _db;
    private readonly IAsyncQueryableExecutor _executor;
    private readonly ICurrentUser _currentUser;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IEmailService _emailService;

    public ZoneService(
        IApplicationDbContext db,
        IAsyncQueryableExecutor executor,
        ICurrentUser currentUser,
        IPasswordHasher passwordHasher,
        IEmailService emailService)
    {
        _db = db;
        _executor = executor;
        _currentUser = currentUser;
        _passwordHasher = passwordHasher;
        _emailService = emailService;
    }

    public async Task<ZoneDto> CreateZoneAsync(
        CreateZoneRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureEnterpriseAdmin();

        var errors = ValidateZoneFields(
            request.Name,
            request.Location,
            request.Pincode,
            request.Description,
            request.Latitude,
            request.Longitude);

        var normalizedName = request.Name?.Trim() ?? string.Empty;
        if (!errors.ContainsKey("name") && await ZoneNameExistsAsync(normalizedName, null, cancellationToken))
        {
            errors["name"] = [$"A zone named '{normalizedName}' already exists."];
        }

        User? existingAdmin = null;
        string? newAdminEmail = null;
        string? newAdminTempPassword = null;

        if (request.AdminId.HasValue)
        {
            if (request.AdminId.Value == Guid.Empty)
            {
                errors["adminId"] = ["Admin ID cannot be empty."];
            }
            else
            {
                existingAdmin = await _executor.FirstOrDefaultAsync(
                    _db.Users.Where(u => u.Id == request.AdminId.Value),
                    cancellationToken);

                if (existingAdmin is null)
                {
                    throw new ResourceNotFoundException($"Admin user '{request.AdminId.Value}' was not found.");
                }

                if (existingAdmin.Role != UserRole.ZoneAdmin)
                {
                    errors["adminId"] = ["Assigned zone administrator must have the ZoneAdmin role."];
                }
                else if (existingAdmin.Status != UserStatus.Active)
                {
                    errors["adminId"] = ["Assigned zone administrator must be active."];
                }
            }
        }
        else
        {
            if (string.IsNullOrWhiteSpace(request.AdminName))
            {
                errors["adminName"] = ["Zone admin name is required when creating a new admin."];
            }

            newAdminEmail = UserInputValidator.NormalizeEmail(request.AdminEmail);
            if (!UserInputValidator.IsValidEmail(newAdminEmail))
            {
                errors["adminEmail"] = ["A valid zone admin email is required."];
            }
            else if (await EmailExistsAsync(newAdminEmail, null, cancellationToken))
            {
                errors["adminEmail"] = [$"An account with email '{newAdminEmail}' already exists."];
            }
        }

        if (errors.Count > 0)
        {
            throw new DomainValidationException("Zone validation failed.", errors);
        }

        var zone = new Zone(Guid.NewGuid())
        {
            Code = $"ZN-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}",
            Name = normalizedName,
            Location = request.Location.Trim(),
            Pincode = request.Pincode.Trim(),
            Description = request.Description?.Trim() ?? string.Empty,
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            Status = ZoneStatus.Active
        };

        var zoneSettings = new ZoneSettings(Guid.NewGuid())
        {
            ZoneId = zone.Id,
            HighConsumptionThreshold = 650m,
            LowConsumptionThreshold = 15m,
            LowVoltageThreshold = 205m,
            HighVoltageThreshold = 250m,
            TamperAlertsEnabled = true,
            AbnormalFrequencyMinutes = 15,
            InactiveMeterHours = 24,
            EmailNotifications = true,
            SmsNotifications = false
        };

        _db.AddEntity(zone);
        _db.AddEntity(zoneSettings);
        await _db.SaveChangesAsync(cancellationToken);

        User assignedAdmin;
        if (existingAdmin is not null)
        {
            existingAdmin.ZoneId = zone.Id;
            _db.UpdateEntity(existingAdmin);
            assignedAdmin = existingAdmin;
        }
        else
        {
            newAdminTempPassword = TemporaryPasswordGenerator.Generate();
            assignedAdmin = new User(Guid.NewGuid(), DateTimeOffset.UtcNow)
            {
                Code = $"ZA-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}",
                Name = request.AdminName!.Trim(),
                Email = newAdminEmail!,
                PasswordHash = _passwordHasher.HashPassword(newAdminTempPassword),
                Phone = string.IsNullOrWhiteSpace(request.AdminPhone) ? null : request.AdminPhone.Trim(),
                Role = UserRole.ZoneAdmin,
                Status = UserStatus.Active,
                ZoneId = zone.Id
            };

            var prefs = new UserNotificationPreference(Guid.NewGuid())
            {
                UserId = assignedAdmin.Id,
                EmailEnabled = true,
                SmsEnabled = true
            };

            _db.AddEntity(assignedAdmin);
            _db.AddEntity(prefs);
        }

        await _db.SaveChangesAsync(cancellationToken);

        zone.AdminId = assignedAdmin.Id;
        var auditLog = AuditLogFactory.Create(
            _currentUser,
            "CreateZone",
            "Zone",
            zone.Code,
            $"Created zone {zone.Name} ({zone.Code}) assigned to {assignedAdmin.Name}.");

        _db.UpdateEntity(zone);
        _db.AddEntity(auditLog);
        await _db.SaveChangesAsync(cancellationToken);

        if (newAdminTempPassword is not null)
        {
            await _emailService.SendCredentialsEmailAsync(
                assignedAdmin.Email,
                assignedAdmin.Name,
                newAdminTempPassword,
                cancellationToken);
        }

        return await BuildZoneDtoAsync(zone, assignedAdmin.Name, cancellationToken);
    }

    public async Task<ZoneDto> UpdateZoneAsync(
        Guid id,
        UpdateZoneRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureEnterpriseAdmin();

        var existing = await _executor.FirstOrDefaultAsync(
            _db.Zones.Where(z => z.Id == id),
            cancellationToken);

        if (existing is null)
        {
            throw new ResourceNotFoundException($"Zone '{id}' was not found.");
        }

        var errors = ValidateZoneFields(
            request.Name,
            request.Location,
            request.Pincode,
            request.Description,
            request.Latitude,
            request.Longitude);

        var normalizedName = request.Name?.Trim() ?? string.Empty;
        if (!errors.ContainsKey("name") && await ZoneNameExistsAsync(normalizedName, existing.Id, cancellationToken))
        {
            errors["name"] = [$"A zone named '{normalizedName}' already exists."];
        }

        User? assignedAdmin = null;
        if (request.AdminId.HasValue)
        {
            if (request.AdminId.Value == Guid.Empty)
            {
                errors["adminId"] = ["Admin ID cannot be empty."];
            }
            else
            {
                assignedAdmin = await _executor.FirstOrDefaultAsync(
                    _db.Users.Where(u => u.Id == request.AdminId.Value),
                    cancellationToken);

                if (assignedAdmin is null)
                {
                    throw new ResourceNotFoundException($"Admin user '{request.AdminId.Value}' was not found.");
                }

                if (assignedAdmin.Role != UserRole.ZoneAdmin)
                {
                    errors["adminId"] = ["Assigned zone administrator must have the ZoneAdmin role."];
                }
                else if (assignedAdmin.Status != UserStatus.Active)
                {
                    errors["adminId"] = ["Assigned zone administrator must be active."];
                }
            }
        }

        if (errors.Count > 0)
        {
            throw new DomainValidationException("Zone validation failed.", errors);
        }

        existing.Name = normalizedName;
        existing.Location = request.Location.Trim();
        existing.Pincode = request.Pincode.Trim();
        existing.Description = request.Description?.Trim() ?? string.Empty;
        existing.Latitude = request.Latitude;
        existing.Longitude = request.Longitude;

        if (assignedAdmin is not null)
        {
            existing.AdminId = assignedAdmin.Id;
            assignedAdmin.ZoneId = existing.Id;
            _db.UpdateEntity(assignedAdmin);
        }

        var adminName = assignedAdmin?.Name;
        if (adminName is null && existing.AdminId.HasValue)
        {
            var adminId = existing.AdminId.Value;
            adminName = await _executor.FirstOrDefaultAsync(
                _db.Users.Where(u => u.Id == adminId).Select(u => u.Name),
                cancellationToken);
        }

        var auditLog = AuditLogFactory.Create(
            _currentUser,
            "UpdateZone",
            "Zone",
            existing.Code,
            $"Updated zone {existing.Name} ({existing.Code}).");

        _db.UpdateEntity(existing);
        _db.AddEntity(auditLog);
        await _db.SaveChangesAsync(cancellationToken);

        return await BuildZoneDtoAsync(existing, adminName, cancellationToken);
    }

    public async Task<ZoneDto> SetZoneStatusAsync(
        Guid id,
        SetZoneStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureEnterpriseAdmin();

        if (!Enum.IsDefined(request.Status))
        {
            throw new DomainValidationException(
                "Invalid zone status.",
                new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
                {
                    ["status"] = ["Zone status must be Active or Deactivated."]
                });
        }

        var existing = await _executor.FirstOrDefaultAsync(
            _db.Zones.Where(z => z.Id == id),
            cancellationToken);

        if (existing is null)
        {
            throw new ResourceNotFoundException($"Zone '{id}' was not found.");
        }

        existing.Status = request.Status;

        string? adminName = null;
        if (existing.AdminId.HasValue)
        {
            var adminId = existing.AdminId.Value;
            adminName = await _executor.FirstOrDefaultAsync(
                _db.Users.Where(u => u.Id == adminId).Select(u => u.Name),
                cancellationToken);
        }

        var action = request.Status == ZoneStatus.Deactivated ? "DeactivateZone" : "ActivateZone";
        var auditLog = AuditLogFactory.Create(
            _currentUser,
            action,
            "Zone",
            existing.Code,
            $"Changed zone {existing.Name} ({existing.Code}) status to {existing.Status}.");

        _db.UpdateEntity(existing);
        _db.AddEntity(auditLog);
        await _db.SaveChangesAsync(cancellationToken);

        return await BuildZoneDtoAsync(existing, adminName, cancellationToken);
    }

    public async Task<ZoneImpactDto> GetDeactivationImpactAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        EnsureEnterpriseAdmin();

        var zone = await _executor.FirstOrDefaultAsync(
            _db.Zones.Where(z => z.Id == id),
            cancellationToken);

        if (zone is null)
        {
            throw new ResourceNotFoundException($"Zone '{id}' was not found.");
        }

        var totalMeters = await _executor.CountAsync(_db.Meters.Where(m => m.ZoneId == id), cancellationToken);
        var activeMeters = await _executor.CountAsync(
            _db.Meters.Where(m => m.ZoneId == id && m.Status == MeterStatus.Active),
            cancellationToken);
        var customerCount = await _executor.CountAsync(
            _db.Users.Where(u => u.ZoneId == id && u.Role == UserRole.EndUser),
            cancellationToken);

        return new ZoneImpactDto(zone.Id, zone.Name, totalMeters, activeMeters, customerCount);
    }

    private void EnsureEnterpriseAdmin()
    {
        if (!_currentUser.IsAuthenticated || _currentUser.Role != UserRole.EnterpriseAdmin)
        {
            throw new ForbiddenAccessException("Only Enterprise administrators can manage zones.");
        }
    }

    private async Task<bool> ZoneNameExistsAsync(
        string normalizedName,
        Guid? excludeZoneId,
        CancellationToken cancellationToken)
    {
        var lowered = normalizedName.ToLowerInvariant();
        return await _executor.AnyAsync(
            _db.Zones.Where(z =>
                z.Name.ToLower() == lowered &&
                (!excludeZoneId.HasValue || z.Id != excludeZoneId.Value)),
            cancellationToken);
    }

    private async Task<bool> EmailExistsAsync(
        string normalizedEmail,
        Guid? excludeUserId,
        CancellationToken cancellationToken) =>
        await _executor.AnyAsync(
            _db.Users.Where(u =>
                u.Email.ToLower() == normalizedEmail &&
                (!excludeUserId.HasValue || u.Id != excludeUserId.Value)),
            cancellationToken);

    private async Task<ZoneDto> BuildZoneDtoAsync(
        Zone zone,
        string? adminName,
        CancellationToken cancellationToken)
    {
        var totalMeters = await _executor.CountAsync(_db.Meters.Where(m => m.ZoneId == zone.Id), cancellationToken);
        var customerCount = await _executor.CountAsync(
            _db.Users.Where(u => u.ZoneId == zone.Id && u.Role == UserRole.EndUser),
            cancellationToken);

        return new ZoneDto(
            zone.Id,
            zone.Code,
            zone.Name,
            zone.Location,
            zone.Pincode,
            zone.Description,
            zone.Latitude,
            zone.Longitude,
            zone.AdminId,
            adminName,
            totalMeters,
            customerCount,
            zone.Status);
    }

    private static Dictionary<string, string[]> ValidateZoneFields(
        string? name,
        string? location,
        string? pincode,
        string? description,
        double? latitude,
        double? longitude)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

        if (string.IsNullOrWhiteSpace(name))
        {
            errors["name"] = ["Zone name is required."];
        }
        else if (name.Trim().Length > 150)
        {
            errors["name"] = ["Zone name must be 150 characters or fewer."];
        }

        if (string.IsNullOrWhiteSpace(location))
        {
            errors["location"] = ["Location is required."];
        }
        else if (location.Trim().Length > 200)
        {
            errors["location"] = ["Location must be 200 characters or fewer."];
        }

        if (string.IsNullOrWhiteSpace(pincode))
        {
            errors["pincode"] = ["Pincode is required."];
        }
        else if (pincode.Trim().Length > 16)
        {
            errors["pincode"] = ["Pincode must be 16 characters or fewer."];
        }

        if (description is not null && description.Trim().Length > 500)
        {
            errors["description"] = ["Description must be 500 characters or fewer."];
        }

        if (latitude.HasValue && (latitude.Value < -90d || latitude.Value > 90d))
        {
            errors["latitude"] = ["Latitude must be between -90 and 90."];
        }

        if (longitude.HasValue && (longitude.Value < -180d || longitude.Value > 180d))
        {
            errors["longitude"] = ["Longitude must be between -180 and 180."];
        }

        return errors;
    }
}
