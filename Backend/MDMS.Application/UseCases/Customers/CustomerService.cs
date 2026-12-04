using System.Text.RegularExpressions;
using MDMS.Application.Common.Audit;
using MDMS.Application.Common.Exceptions;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Security;
using MDMS.Application.DTOs;
using MDMS.Domain.Common;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;

namespace MDMS.Application.UseCases.Customers;

public sealed class CustomerService : ICustomerService
{
    private static readonly Regex EmailPattern = new(@"^[^\s@]+@[^\s@]+\.[^\s@]+$", RegexOptions.Compiled);

    private readonly IApplicationDbContext _db;
    private readonly IAsyncQueryableExecutor _executor;
    private readonly ICurrentUser _currentUser;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IEmailService _emailService;

    public CustomerService(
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

    public async Task<CustomerDto> CreateCustomerAsync(
        CreateCustomerRequest request,
        CancellationToken cancellationToken = default)
    {
        var zone = await EnsureZoneAdminWithActiveZoneAsync(cancellationToken);
        var errors = ValidateCustomerFields(request.Name, request.Email, request.Phone);

        var normalizedEmail = NormalizeEmail(request.Email);
        if (!errors.ContainsKey("email") && await EmailExistsAsync(normalizedEmail, null, cancellationToken))
        {
            errors["email"] = [$"An account with email '{normalizedEmail}' already exists."];
        }

        if (errors.Count > 0)
        {
            throw new DomainValidationException("Customer validation failed.", errors);
        }

        var tempPassword = TemporaryPasswordGenerator.Generate();
        var customer = BuildCustomerEntity(request, normalizedEmail, zone.Id, tempPassword);
        var preferences = new UserNotificationPreference(Guid.NewGuid())
        {
            UserId = customer.Id,
            EmailEnabled = true,
            SmsEnabled = false
        };

        await _db.ExecuteInTransactionAsync(async ct =>
        {
            customer.Code = (await _db.AllocateDisplayCodesAsync("U", 3, 1, ct))[0];
            var auditLog = AuditLogFactory.Create(
                _currentUser,
                "CreateCustomer",
                "User",
                customer.Code,
                $"Created customer {customer.Name} ({customer.Email}) in zone {zone.Name} ({zone.Code}).");

            _db.AddEntity(customer);
            _db.AddEntity(preferences);
            _db.AddEntity(auditLog);
            await _db.SaveChangesAsync(ct);
        }, cancellationToken);

        await _emailService.SendCredentialsEmailAsync(
            customer.Email,
            customer.Name,
            tempPassword,
            cancellationToken);

        return MapToDto(customer, zone.Name, 0);
    }

    public async Task<CsvImportValidationResult> ValidateImportAsync(
        CsvImportValidationRequest<CustomerCsvRow> request,
        CancellationToken cancellationToken = default)
    {
        await EnsureZoneAdminWithActiveZoneAsync(cancellationToken);
        var rows = request.Rows ?? [];
        if (rows.Count == 0)
        {
            return new CsvImportValidationResult([new(1, "CSV", "Add at least one data row below the header.")]);
        }

        var duplicateEmails = rows
            .Select(row => NormalizeEmail(row?.Email))
            .Where(email => email.Length > 0)
            .GroupBy(email => email)
            .Where(group => group.Skip(1).Any())
            .Select(group => group.Key)
            .ToHashSet();

        var errors = new List<CsvImportValidationError>();
        for (var i = 0; i < rows.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var row = rows[i];
            var rowNumber = i + 2;
            var fieldErrors = ValidateCustomerFields(row?.Name, row?.Email, row?.Phone);
            foreach (var (column, messages) in fieldErrors)
            {
                errors.AddRange(messages.Select(message => new CsvImportValidationError(rowNumber, column, message)));
            }

            var email = NormalizeEmail(row?.Email);
            if (duplicateEmails.Contains(email))
            {
                errors.Add(new(rowNumber, "email", "This email appears more than once in the file."));
            }
            if (!fieldErrors.ContainsKey("email") && await EmailExistsAsync(email, null, cancellationToken))
            {
                errors.Add(new(rowNumber, "email", "An account with this email already exists."));
            }
        }

        return new CsvImportValidationResult(errors);
    }

    public async Task<CsvImportResult> ImportCsvAsync(
        CsvImportValidationRequest<CustomerCsvRow> request,
        CancellationToken cancellationToken = default)
    {
        var validation = await ValidateImportAsync(request, cancellationToken);
        var invalidRows = validation.Errors.Select(error => error.Row).ToHashSet();
        var rows = request.Rows ?? [];
        var importedCount = 0;

        for (var index = 0; index < rows.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (rows[index] is not { } row || invalidRows.Contains(index + 2)) continue;

            try
            {
                await CreateCustomerAsync(new CreateCustomerRequest(
                    row.Name ?? string.Empty, row.Email ?? string.Empty, row.Phone), cancellationToken);
                importedCount++;
            }
            catch (Exception error) when (error is DomainValidationException or ResourceNotFoundException)
            {
                // The row can become invalid between preview validation and the write.
            }
        }

        return new CsvImportResult(importedCount, rows.Count - importedCount);
    }

    public async Task<BatchImportResultDto<CustomerDto>> ImportCustomersAsync(
        BatchImportCustomersRequest request,
        CancellationToken cancellationToken = default)
    {
        var zone = await EnsureZoneAdminWithActiveZoneAsync(cancellationToken);

        var items = request.Items ?? [];
        if (items.Count == 0)
        {
            throw new DomainValidationException(
                "At least one customer row is required for import.",
                new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
                {
                    ["items"] = ["Import batch cannot be empty."]
                });
        }

        var errors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        var seenEmails = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var prefix = $"items[{i}]";
            var rowErrors = ValidateCustomerFields(item.Name, item.Email, item.Phone);

            foreach (var kvp in rowErrors)
            {
                errors[$"{prefix}.{kvp.Key}"] = kvp.Value;
            }

            if (!rowErrors.ContainsKey("email"))
            {
                var normalizedEmail = NormalizeEmail(item.Email);
                if (!seenEmails.Add(normalizedEmail))
                {
                    errors[$"{prefix}.email"] = [$"Duplicate email '{normalizedEmail}' in import batch."];
                }
                else if (await EmailExistsAsync(normalizedEmail, null, cancellationToken))
                {
                    errors[$"{prefix}.email"] = [$"An account with email '{normalizedEmail}' already exists."];
                }
            }
        }

        if (errors.Count > 0)
        {
            throw new DomainValidationException("One or more customer import rows failed validation.", errors);
        }

        var created = new List<(User User, string TempPassword)>(items.Count);
        await _db.ExecuteInTransactionAsync(async ct =>
        {
            var codes = await _db.AllocateDisplayCodesAsync("U", 3, items.Count, ct);
            foreach (var item in items)
            {
                var tempPassword = TemporaryPasswordGenerator.Generate();
                var customer = BuildCustomerEntity(item, NormalizeEmail(item.Email), zone.Id, tempPassword);
                customer.Code = codes[created.Count];
                var preferences = new UserNotificationPreference(Guid.NewGuid())
                {
                    UserId = customer.Id,
                    EmailEnabled = true,
                    SmsEnabled = false
                };

                _db.AddEntity(customer);
                _db.AddEntity(preferences);
                created.Add((customer, tempPassword));
            }

            var auditLog = AuditLogFactory.Create(
                _currentUser,
                "ImportCustomers",
                "User",
                created.Count.ToString(),
                $"Imported {created.Count} customer(s) into zone {zone.Name} ({zone.Code}).");

            _db.AddEntity(auditLog);
            await _db.SaveChangesAsync(ct);
        }, cancellationToken);

        foreach (var (user, tempPassword) in created)
        {
            await _emailService.SendCredentialsEmailAsync(
                user.Email,
                user.Name,
                tempPassword,
                cancellationToken);
        }

        var dtos = created
            .Select(entry => MapToDto(entry.User, zone.Name, 0))
            .ToList();

        return new BatchImportResultDto<CustomerDto>(dtos.Count, dtos);
    }

    public async Task<CustomerDto> UpdateCustomerAsync(
        Guid id,
        UpdateCustomerRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureCanManageExistingCustomers();

        var existing = await FindCustomerOrThrowAsync(id, cancellationToken);
        EnsureZoneAccess(existing);

        var errors = ValidateCustomerFields(request.Name, request.Email, request.Phone);
        var normalizedEmail = NormalizeEmail(request.Email);
        if (!errors.ContainsKey("email") && await EmailExistsAsync(normalizedEmail, existing.Id, cancellationToken))
        {
            errors["email"] = [$"An account with email '{normalizedEmail}' already exists."];
        }

        if (errors.Count > 0)
        {
            throw new DomainValidationException("Customer validation failed.", errors);
        }

        existing.Name = request.Name.Trim();
        existing.Email = normalizedEmail;
        existing.Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();

        var zoneName = await ResolveZoneNameAsync(existing.ZoneId, cancellationToken);
        var meterCount = await _executor.CountAsync(_db.Meters.Where(m => m.OwnerId == existing.Id), cancellationToken);

        var auditLog = AuditLogFactory.Create(
            _currentUser,
            "UpdateCustomer",
            "User",
            existing.Code,
            $"Updated customer {existing.Name} ({existing.Email}).");

        _db.UpdateEntity(existing);
        _db.AddEntity(auditLog);
        await _db.SaveChangesAsync(cancellationToken);

        return MapToDto(existing, zoneName, meterCount);
    }

    public async Task<CustomerDto> SetCustomerStatusAsync(
        Guid id,
        SetCustomerStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureCanManageExistingCustomers();

        if (!Enum.IsDefined(request.Status))
        {
            throw new DomainValidationException(
                "Invalid customer status.",
                new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
                {
                    ["status"] = ["Status must be Active or Deactivated."]
                });
        }

        var existing = await FindCustomerOrThrowAsync(id, cancellationToken);
        EnsureZoneAccess(existing);

        existing.Status = request.Status;
        existing.DeactivatedAtUtc = request.Status == UserStatus.Deactivated
            ? DateTimeOffset.UtcNow
            : null;

        var zoneName = await ResolveZoneNameAsync(existing.ZoneId, cancellationToken);
        var meterCount = await _executor.CountAsync(_db.Meters.Where(m => m.OwnerId == existing.Id), cancellationToken);

        var action = request.Status == UserStatus.Deactivated
            ? "DeactivateCustomer"
            : "ActivateCustomer";

        var auditLog = AuditLogFactory.Create(
            _currentUser,
            action,
            "User",
            existing.Code,
            $"Changed customer {existing.Name} ({existing.Email}) status to {existing.Status}.");

        _db.UpdateEntity(existing);
        _db.AddEntity(auditLog);
        await _db.SaveChangesAsync(cancellationToken);

        return MapToDto(existing, zoneName, meterCount);
    }

    private async Task<Zone> EnsureZoneAdminWithActiveZoneAsync(CancellationToken cancellationToken)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.Role != UserRole.ZoneAdmin)
        {
            throw new ForbiddenAccessException("Only Zone administrators can add customers.");
        }

        if (!_currentUser.ZoneId.HasValue)
        {
            throw new ForbiddenAccessException("Zone administrator account is not assigned to a zone.");
        }

        var zone = await _executor.FirstOrDefaultAsync(
            _db.Zones.Where(z => z.Id == _currentUser.ZoneId.Value),
            cancellationToken);

        if (zone is null)
        {
            throw new ResourceNotFoundException($"Zone '{_currentUser.ZoneId.Value}' was not found.");
        }

        if (zone.Status != ZoneStatus.Active)
        {
            throw new DomainValidationException(
                "Customers cannot be added to a deactivated zone.",
                new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
                {
                    ["zoneId"] = ["Target zone is deactivated."]
                });
        }

        return zone;
    }

    private void EnsureCanManageExistingCustomers()
    {
        if (!_currentUser.IsAuthenticated ||
            (_currentUser.Role != UserRole.ZoneAdmin && _currentUser.Role != UserRole.EnterpriseAdmin))
        {
            throw new ForbiddenAccessException("Only Zone or Enterprise administrators can manage customers.");
        }
    }

    private void EnsureZoneAccess(User customer)
    {
        if (_currentUser.Role == UserRole.ZoneAdmin &&
            (!_currentUser.ZoneId.HasValue || customer.ZoneId != _currentUser.ZoneId.Value))
        {
            throw new ForbiddenAccessException("Zone administrators can only modify customers in their assigned zone.");
        }
    }

    private async Task<User> FindCustomerOrThrowAsync(Guid id, CancellationToken cancellationToken)
    {
        var user = await _executor.FirstOrDefaultAsync(
            _db.Users.Where(u => u.Id == id && u.Role == UserRole.EndUser),
            cancellationToken);

        return user ?? throw new ResourceNotFoundException($"Customer '{id}' was not found.");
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

    private async Task<string?> ResolveZoneNameAsync(Guid? zoneId, CancellationToken cancellationToken)
    {
        if (!zoneId.HasValue) return null;
        return await _executor.FirstOrDefaultAsync(
            _db.Zones.Where(z => z.Id == zoneId.Value).Select(z => z.Name),
            cancellationToken);
    }

    private User BuildCustomerEntity(
        CreateCustomerRequest request,
        string normalizedEmail,
        Guid zoneId,
        string tempPassword)
    {
        var now = DateTimeOffset.UtcNow;
        return new User(Guid.NewGuid(), now)
        {
            Name = request.Name.Trim(),
            Email = normalizedEmail,
            PasswordHash = _passwordHasher.HashPassword(tempPassword),
            Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim(),
            Role = UserRole.EndUser,
            Status = UserStatus.Active,
            ZoneId = zoneId
        };
    }

    private static Dictionary<string, string[]> ValidateCustomerFields(
        string? name,
        string? email,
        string? phone)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

        if (string.IsNullOrWhiteSpace(name))
        {
            errors["name"] = ["Customer name is required."];
        }
        else if (name.Trim().Length > 150)
        {
            errors["name"] = ["Customer name must be 150 characters or fewer."];
        }

        var normalizedEmail = NormalizeEmail(email);
        if (string.IsNullOrWhiteSpace(normalizedEmail))
        {
            errors["email"] = ["Email address is required."];
        }
        else if (normalizedEmail.Length > 200 || !EmailPattern.IsMatch(normalizedEmail))
        {
            errors["email"] = ["Please provide a valid email address."];
        }

        if (!string.IsNullOrWhiteSpace(phone) && phone.Trim().Length > 32)
        {
            errors["phone"] = ["Phone number must be 32 characters or fewer."];
        }

        return errors;
    }

    private static string NormalizeEmail(string? email) =>
        email?.Trim().ToLowerInvariant() ?? string.Empty;

    private static CustomerDto MapToDto(User user, string? zoneName, int meterCount) =>
        new(
            user.Id,
            user.Code,
            user.Name,
            user.Email,
            user.Phone,
            user.Status,
            user.ZoneId,
            zoneName,
            meterCount,
            user.CreatedAtUtc);
}
