using System.Security.Cryptography;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.DTOs;
using MDMS.Domain.Common;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;

namespace MDMS.Application.UseCases.Customers;

public sealed class CustomerWriteService : ICustomerWriteService
{
    private const string UpperChars = "ABCDEFGHJKLMNPQRSTUVWXYZ";
    private const string LowerChars = "abcdefghijkmnopqrstuvwxyz";
    private const string DigitChars = "23456789";
    private const string SymbolChars = "!@#$%^&*";
    private const string AllPasswordChars = UpperChars + LowerChars + DigitChars + SymbolChars;

    private readonly IApplicationDbContext _db;
    private readonly IAsyncQueryableExecutor _executor;
    private readonly ICurrentUser _currentUser;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IEmailSender _emailSender;

    public CustomerWriteService(
        IApplicationDbContext db,
        IAsyncQueryableExecutor executor,
        ICurrentUser currentUser,
        IPasswordHasher passwordHasher,
        IEmailSender emailSender)
    {
        _db = db;
        _executor = executor;
        _currentUser = currentUser;
        _passwordHasher = passwordHasher;
        _emailSender = emailSender;
    }

    public async Task<CustomerDto> CreateCustomerAsync(
        CreateCustomerRequest request,
        CancellationToken cancellationToken = default)
    {
        var zoneId = EnsureZoneAdminWithZone();

        var created = await CreateUserWithCredentialsAsync(
            new CreateUserWithCredentialsRequest(
                request.Name,
                request.Email,
                request.Phone,
                UserRole.EndUser,
                zoneId,
                AuditAction: "CreateCustomer",
                AuditDetails: $"Created customer '{request.Email.Trim().ToLowerInvariant()}' in zone '{zoneId}'."),
            cancellationToken);

        return new CustomerDto(
            created.Id,
            created.Code,
            created.Name,
            created.Email,
            created.Phone,
            created.Status,
            created.ZoneId,
            created.ZoneName,
            created.MeterCount,
            created.CreatedAtUtc);
    }

    public async Task<UserDto> CreateUserWithCredentialsAsync(
        CreateUserWithCredentialsRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            throw new DomainValidationException("Name is required.");
        }

        var normalizedEmail = NormalizeAndValidateEmail(request.Email);
        if (!Enum.IsDefined(request.Role))
        {
            throw new DomainValidationException("User role is invalid.");
        }

        var emailExists = await _executor.AnyAsync(
            _db.Users.Where(u => u.Email.ToLower() == normalizedEmail),
            cancellationToken);

        if (emailExists)
        {
            throw new DuplicateEmailException(normalizedEmail);
        }

        string? zoneName = null;
        if (request.ZoneId.HasValue)
        {
            zoneName = await _executor.FirstOrDefaultAsync(
                _db.Zones.Where(z => z.Id == request.ZoneId.Value).Select(z => z.Name),
                cancellationToken);

            if (zoneName is null)
            {
                throw new EntityNotFoundException($"Zone '{request.ZoneId.Value}' was not found.");
            }
        }

        var now = DateTimeOffset.UtcNow;
        var temporaryPassword = GenerateRandomPassword(14);
        var passwordHash = _passwordHasher.HashPassword(temporaryPassword);

        var user = new User(Guid.NewGuid(), now)
        {
            Code = GenerateUserCode(request.Role),
            Name = request.Name.Trim(),
            Email = normalizedEmail,
            PasswordHash = passwordHash,
            Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim(),
            Role = request.Role,
            Status = UserStatus.Active,
            ZoneId = request.ZoneId
        };

        var preferences = new UserNotificationPreference(Guid.NewGuid())
        {
            UserId = user.Id,
            EmailEnabled = true,
            SmsEnabled = false
        };

        var actorName = await ResolveActorNameAsync(cancellationToken);
        var auditLog = CreateAuditLog(
            actorName,
            request.AuditAction ?? "CreateUser",
            "User",
            user.Id,
            request.AuditDetails ?? $"Created {request.Role} user '{user.Email}'.",
            now);

        _db.AddEntity(user);
        _db.AddEntity(preferences);
        _db.AddEntity(auditLog);
        await _db.SaveChangesAsync(cancellationToken);

        await _emailSender.SendCredentialsEmailAsync(
            user.Email,
            user.Name,
            user.Role,
            zoneName,
            temporaryPassword,
            cancellationToken);

        return new UserDto(
            user.Id,
            user.Code,
            user.Name,
            user.Email,
            user.Phone,
            user.Role,
            user.Status,
            user.ZoneId,
            zoneName,
            0,
            user.CreatedAtUtc,
            user.DeactivatedAtUtc);
    }

    public async Task<CustomerDto> UpdateCustomerAsync(
        Guid id,
        UpdateCustomerRequest request,
        CancellationToken cancellationToken = default)
    {
        var zoneId = EnsureZoneAdminWithZone();
        if (id == Guid.Empty)
        {
            throw new DomainValidationException("Customer ID must be a non-empty GUID.");
        }

        var customer = await FindCustomerInZoneAsync(id, zoneId, cancellationToken);
        var normalizedEmail = NormalizeAndValidateEmail(request.Email);

        var duplicateEmail = await _executor.AnyAsync(
            _db.Users.Where(u => u.Id != id && u.Email.ToLower() == normalizedEmail),
            cancellationToken);

        if (duplicateEmail)
        {
            throw new DuplicateEmailException(normalizedEmail);
        }

        var now = DateTimeOffset.UtcNow;
        customer.UpdateProfileDetails(request.Name, normalizedEmail, request.Phone, now);

        var actorName = await ResolveActorNameAsync(cancellationToken);
        var auditLog = CreateAuditLog(
            actorName,
            "UpdateCustomer",
            "User",
            customer.Id,
            $"Updated customer '{customer.Email}'.",
            now);

        _db.UpdateEntity(customer);
        _db.AddEntity(auditLog);
        await _db.SaveChangesAsync(cancellationToken);

        return await MapCustomerDtoAsync(customer, cancellationToken);
    }

    public async Task<CustomerDto> SetCustomerStatusAsync(
        Guid id,
        SetCustomerStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        var zoneId = EnsureZoneAdminWithZone();
        if (id == Guid.Empty)
        {
            throw new DomainValidationException("Customer ID must be a non-empty GUID.");
        }

        var customer = await FindCustomerInZoneAsync(id, zoneId, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        customer.SetStatus(request.Status, now);

        var actorName = await ResolveActorNameAsync(cancellationToken);
        var action = request.Status == UserStatus.Deactivated ? "DeactivateCustomer" : "ActivateCustomer";
        var auditLog = CreateAuditLog(
            actorName,
            action,
            "User",
            customer.Id,
            $"Set customer '{customer.Email}' status to '{request.Status}'.",
            now);

        _db.UpdateEntity(customer);
        _db.AddEntity(auditLog);
        await _db.SaveChangesAsync(cancellationToken);

        return await MapCustomerDtoAsync(customer, cancellationToken);
    }

    private Guid EnsureZoneAdminWithZone()
    {
        if (_currentUser.Role != UserRole.ZoneAdmin)
        {
            throw new ForbiddenDomainException("Only ZoneAdmin users may manage customers.");
        }

        if (!_currentUser.ZoneId.HasValue || _currentUser.ZoneId.Value == Guid.Empty)
        {
            throw new ForbiddenDomainException("ZoneAdmin caller must have an assigned zone.");
        }

        return _currentUser.ZoneId.Value;
    }

    private async Task<User> FindCustomerInZoneAsync(
        Guid id,
        Guid zoneId,
        CancellationToken cancellationToken)
    {
        var customer = await _executor.FirstOrDefaultAsync(
            _db.Users.Where(u => u.Id == id && u.Role == UserRole.EndUser),
            cancellationToken);

        if (customer is null)
        {
            throw new EntityNotFoundException($"Customer '{id}' was not found.");
        }

        if (customer.ZoneId != zoneId)
        {
            throw new ForbiddenDomainException("Zone administrators can only manage customers in their assigned zone.");
        }

        return customer;
    }

    private async Task<CustomerDto> MapCustomerDtoAsync(User customer, CancellationToken cancellationToken)
    {
        var zoneName = customer.ZoneId.HasValue
            ? await _executor.FirstOrDefaultAsync(
                _db.Zones.Where(z => z.Id == customer.ZoneId.Value).Select(z => z.Name),
                cancellationToken)
            : null;

        var meterCount = await _executor.CountAsync(
            _db.Meters.Where(m => m.OwnerId == customer.Id),
            cancellationToken);

        return new CustomerDto(
            customer.Id,
            customer.Code,
            customer.Name,
            customer.Email,
            customer.Phone,
            customer.Status,
            customer.ZoneId,
            zoneName,
            meterCount,
            customer.CreatedAtUtc);
    }

    private async Task<string> ResolveActorNameAsync(CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue)
        {
            return _currentUser.Role?.ToString() ?? "System";
        }

        var name = await _executor.FirstOrDefaultAsync(
            _db.Users.Where(u => u.Id == _currentUser.UserId.Value).Select(u => u.Name),
            cancellationToken);

        return string.IsNullOrWhiteSpace(name)
            ? _currentUser.Role?.ToString() ?? "System"
            : name;
    }

    private AuditLog CreateAuditLog(
        string actorName,
        string action,
        string resource,
        Guid resourceId,
        string details,
        DateTimeOffset utcNow) =>
        new(Guid.NewGuid())
        {
            Code = $"AUD-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}",
            TimestampUtc = utcNow,
            UserId = _currentUser.UserId,
            UserName = actorName,
            Action = action,
            Resource = resource,
            ResourceId = resourceId.ToString(),
            Status = AuditLogStatus.Success,
            Details = details
        };

    private static string NormalizeAndValidateEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            throw new DomainValidationException("Email is required.");
        }

        var trimmed = email.Trim().ToLowerInvariant();
        var atIndex = trimmed.IndexOf('@');
        if (atIndex <= 0 || atIndex >= trimmed.Length - 1 || !trimmed[(atIndex + 1)..].Contains('.'))
        {
            throw new DomainValidationException("Email format is invalid.");
        }

        return trimmed;
    }

    private static string GenerateUserCode(UserRole role)
    {
        var prefix = role switch
        {
            UserRole.EnterpriseAdmin => "EA",
            UserRole.ZoneAdmin => "ZA",
            _ => "U"
        };
        return $"{prefix}{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
    }

    private static string GenerateRandomPassword(int length)
    {
        var effectiveLength = Math.Max(length, 10);
        var chars = new char[effectiveLength];
        chars[0] = UpperChars[RandomNumberGenerator.GetInt32(UpperChars.Length)];
        chars[1] = LowerChars[RandomNumberGenerator.GetInt32(LowerChars.Length)];
        chars[2] = DigitChars[RandomNumberGenerator.GetInt32(DigitChars.Length)];
        chars[3] = SymbolChars[RandomNumberGenerator.GetInt32(SymbolChars.Length)];

        for (var i = 4; i < effectiveLength; i++)
        {
            chars[i] = AllPasswordChars[RandomNumberGenerator.GetInt32(AllPasswordChars.Length)];
        }

        RandomNumberGenerator.Shuffle(chars);
        return new string(chars);
    }
}
