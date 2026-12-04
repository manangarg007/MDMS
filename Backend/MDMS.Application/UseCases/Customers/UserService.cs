using MDMS.Application.Common.Audit;
using MDMS.Application.Common.Exceptions;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Security;
using MDMS.Application.DTOs;
using MDMS.Domain.Common;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;

namespace MDMS.Application.UseCases.Customers;

public sealed class UserService : IUserService
{
    private readonly IApplicationDbContext _db;
    private readonly IAsyncQueryableExecutor _executor;
    private readonly ICurrentUser _currentUser;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IEmailService _emailService;

    public UserService(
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

    public async Task<UserDto> CreateUserWithCredentialsAsync(
        CreateUserWithCredentialsRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureEnterpriseAdmin();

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
            _db.Users.Where(u => u.Email.ToLower() == normalizedEmail),
            cancellationToken))
        {
            errors["email"] = [$"An account with email '{normalizedEmail}' already exists."];
        }

        if (!string.IsNullOrWhiteSpace(request.Phone) && request.Phone.Trim().Length > 32)
        {
            errors["phone"] = ["Phone number must be 32 characters or fewer."];
        }

        if (!Enum.IsDefined(request.Role))
        {
            errors["role"] = ["User role is invalid."];
        }

        string? zoneName = null;
        if (request.ZoneId.HasValue)
        {
            if (request.ZoneId.Value == Guid.Empty)
            {
                errors["zoneId"] = ["Zone ID cannot be empty."];
            }
            else
            {
                var zoneId = request.ZoneId.Value;
                var zone = await _executor.FirstOrDefaultAsync(
                    _db.Zones.Where(z => z.Id == zoneId),
                    cancellationToken);

                if (zone is null)
                {
                    throw new ResourceNotFoundException($"Zone '{zoneId}' was not found.");
                }

                if (zone.Status != ZoneStatus.Active)
                {
                    errors["zoneId"] = ["Users cannot be assigned to a deactivated zone."];
                }

                zoneName = zone.Name;
            }
        }

        if (errors.Count > 0)
        {
            throw new DomainValidationException("User validation failed.", errors);
        }

        var tempPassword = TemporaryPasswordGenerator.Generate();
        var codePrefix = request.Role switch
        {
            UserRole.ZoneAdmin => "ZA",
            UserRole.EnterpriseAdmin => "E",
            _ => "U"
        };

        var user = new User(Guid.NewGuid(), DateTimeOffset.UtcNow)
        {
            Name = request.Name.Trim(),
            Email = normalizedEmail,
            PasswordHash = _passwordHasher.HashPassword(tempPassword),
            Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim(),
            Role = request.Role,
            Status = UserStatus.Active,
            ZoneId = request.Role == UserRole.EnterpriseAdmin ? null : request.ZoneId
        };

        var prefs = new UserNotificationPreference(Guid.NewGuid())
        {
            UserId = user.Id,
            EmailEnabled = true,
            SmsEnabled = request.Role != UserRole.EndUser
        };

        await _db.ExecuteInTransactionAsync(async ct =>
        {
            var minimumDigits = request.Role == UserRole.EndUser ? 3 : 2;
            user.Code = (await _db.AllocateDisplayCodesAsync(codePrefix, minimumDigits, 1, ct))[0];
            var auditLog = AuditLogFactory.Create(
                _currentUser,
                "CreateUser",
                "User",
                user.Code,
                $"Created {user.Role} user {user.Name} ({user.Email}).");

            _db.AddEntity(user);
            _db.AddEntity(prefs);
            _db.AddEntity(auditLog);
            await _db.SaveChangesAsync(ct);
        }, cancellationToken);

        await _emailService.SendCredentialsEmailAsync(
            user.Email,
            user.Name,
            tempPassword,
            cancellationToken);

        return MapToDto(user, zoneName, 0);
    }

    public async Task<UserDto> UpdateUserAsync(
        Guid id,
        UpdateUserRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureEnterpriseAdmin();

        var existing = await _executor.FirstOrDefaultAsync(
            _db.Users.Where(u => u.Id == id),
            cancellationToken);

        if (existing is null)
        {
            throw new ResourceNotFoundException($"User '{id}' was not found.");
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
            _db.Users.Where(u => u.Email.ToLower() == normalizedEmail && u.Id != existing.Id),
            cancellationToken))
        {
            errors["email"] = [$"An account with email '{normalizedEmail}' already exists."];
        }

        if (!string.IsNullOrWhiteSpace(request.Phone) && request.Phone.Trim().Length > 32)
        {
            errors["phone"] = ["Phone number must be 32 characters or fewer."];
        }

        string? zoneName = null;
        if (request.ZoneId.HasValue)
        {
            if (request.ZoneId.Value == Guid.Empty)
            {
                errors["zoneId"] = ["Zone ID cannot be empty."];
            }
            else
            {
                var zoneId = request.ZoneId.Value;
                var zone = await _executor.FirstOrDefaultAsync(
                    _db.Zones.Where(z => z.Id == zoneId),
                    cancellationToken);

                if (zone is null)
                {
                    throw new ResourceNotFoundException($"Zone '{zoneId}' was not found.");
                }

                if (zone.Status != ZoneStatus.Active)
                {
                    errors["zoneId"] = ["Users cannot be assigned to a deactivated zone."];
                }

                zoneName = zone.Name;
            }
        }

        if (errors.Count > 0)
        {
            throw new DomainValidationException("User validation failed.", errors);
        }

        existing.Name = request.Name.Trim();
        existing.Email = normalizedEmail;
        existing.Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();
        if (existing.Role != UserRole.EnterpriseAdmin)
        {
            existing.ZoneId = request.ZoneId;
        }

        var meterCount = await _executor.CountAsync(_db.Meters.Where(m => m.OwnerId == existing.Id), cancellationToken);
        var auditLog = AuditLogFactory.Create(
            _currentUser,
            "UpdateUser",
            "User",
            existing.Code,
            $"Updated user {existing.Name} ({existing.Email}).");

        _db.UpdateEntity(existing);
        _db.AddEntity(auditLog);
        await _db.SaveChangesAsync(cancellationToken);

        return MapToDto(existing, zoneName, meterCount);
    }

    public async Task<UserDto> SetUserStatusAsync(
        Guid id,
        SetUserStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureEnterpriseAdmin();

        if (!Enum.IsDefined(request.Status))
        {
            throw new DomainValidationException(
                "Invalid user status.",
                new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
                {
                    ["status"] = ["User status must be Active or Deactivated."]
                });
        }

        if (_currentUser.UserId == id && request.Status == UserStatus.Deactivated)
        {
            throw new DomainValidationException(
                "You cannot deactivate your own account.",
                new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
                {
                    ["status"] = ["You cannot deactivate the currently signed-in administrator account."]
                });
        }

        var existing = await _executor.FirstOrDefaultAsync(
            _db.Users.Where(u => u.Id == id),
            cancellationToken);

        if (existing is null)
        {
            throw new ResourceNotFoundException($"User '{id}' was not found.");
        }

        existing.Status = request.Status;
        existing.DeactivatedAtUtc = request.Status == UserStatus.Deactivated
            ? DateTimeOffset.UtcNow
            : null;

        string? zoneName = null;
        if (existing.ZoneId.HasValue)
        {
            var zoneId = existing.ZoneId.Value;
            zoneName = await _executor.FirstOrDefaultAsync(
                _db.Zones.Where(z => z.Id == zoneId).Select(z => z.Name),
                cancellationToken);
        }

        var meterCount = await _executor.CountAsync(_db.Meters.Where(m => m.OwnerId == existing.Id), cancellationToken);
        var action = request.Status == UserStatus.Deactivated ? "DeactivateUser" : "ActivateUser";
        var auditLog = AuditLogFactory.Create(
            _currentUser,
            action,
            "User",
            existing.Code,
            $"Changed user {existing.Name} ({existing.Email}) status to {existing.Status}.");

        _db.UpdateEntity(existing);
        _db.AddEntity(auditLog);
        await _db.SaveChangesAsync(cancellationToken);

        return MapToDto(existing, zoneName, meterCount);
    }

    private void EnsureEnterpriseAdmin()
    {
        if (!_currentUser.IsAuthenticated || _currentUser.Role != UserRole.EnterpriseAdmin)
        {
            throw new ForbiddenAccessException("Only Enterprise administrators can manage users.");
        }
    }

    private static UserDto MapToDto(User user, string? zoneName, int meterCount) =>
        new(
            user.Id,
            user.Code,
            user.Name,
            user.Email,
            user.Phone,
            user.Role,
            user.Status,
            user.ZoneId,
            zoneName,
            meterCount,
            user.CreatedAtUtc,
            user.DeactivatedAtUtc);
}
