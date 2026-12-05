using System.Globalization;
using MDMS.Application.Common.Audit;
using MDMS.Application.Common.Exceptions;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Security;
using MDMS.Application.DTOs;
using MDMS.Domain.Common;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;

namespace MDMS.Application.UseCases.Meters;

public sealed class MeterService : IMeterService
{
    private readonly IApplicationDbContext _db;
    private readonly IAsyncQueryableExecutor _executor;
    private readonly ICurrentUser _currentUser;

    public MeterService(
        IApplicationDbContext db,
        IAsyncQueryableExecutor executor,
        ICurrentUser currentUser)
    {
        _db = db;
        _executor = executor;
        _currentUser = currentUser;
    }

    public async Task<MeterDto> CreateMeterAsync(
        CreateMeterRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureCanManageMeters();
        var targetZoneId = ResolveTargetZoneId(request.ZoneId);

        ValidateMeterFields(
            request.MeterNumber,
            request.OwnerId,
            request.Address,
            request.InstalledDate,
            request.TariffCategory,
            request.LastReading,
            request.Status);

        var normalizedMeterNumber = request.MeterNumber.Trim();
        var (zone, owner) = await ValidateZoneOwnerAndUniquenessAsync(
            normalizedMeterNumber,
            request.OwnerId,
            targetZoneId,
            excludeMeterId: null,
            cancellationToken);

        var meter = new Meter(Guid.NewGuid())
        {
            MeterNumber = normalizedMeterNumber,
            OwnerId = owner.Id,
            ZoneId = zone.Id,
            Address = request.Address.Trim(),
            Status = request.Status,
            LastReading = request.LastReading,
            LastReadingAtUtc = request.LastReading > 0 ? DateTimeOffset.UtcNow : null,
            InstalledDate = request.InstalledDate,
            TariffCategory = request.TariffCategory
        };

        await _db.ExecuteInTransactionAsync(async ct =>
        {
            meter.Code = (await _db.AllocateDisplayCodesAsync("M", 3, 1, ct))[0];
            var auditLog = AuditLogFactory.Create(
                _currentUser,
                "CreateMeter",
                "Meter",
                meter.Code,
                $"Created meter {meter.MeterNumber} for {owner.Name} in zone {zone.Name} ({zone.Code}).");

            _db.AddEntity(meter);
            _db.AddEntity(auditLog);
            await _db.SaveChangesAsync(ct);
        }, cancellationToken);

        return MapToDto(meter, owner.Name, zone.Name);
    }

    public async Task<MeterDto> UpdateMeterAsync(
        Guid id,
        UpdateMeterRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureCanManageMeters();

        var existing = await _executor.FirstOrDefaultAsync(
            _db.Meters.Where(m => m.Id == id),
            cancellationToken);

        if (existing is null)
        {
            throw new ResourceNotFoundException($"Meter '{id}' was not found.");
        }

        ConcurrencyGuard.EnsureCurrent(existing.ConcurrencyToken, request.ConcurrencyToken, "Meter");

        EnsureZoneAccessForExistingMeter(existing);

        var targetZoneId = ResolveTargetZoneId(request.ZoneId ?? existing.ZoneId);

        ValidateMeterFields(
            request.MeterNumber,
            request.OwnerId,
            request.Address,
            request.InstalledDate,
            request.TariffCategory,
            request.LastReading,
            existing.Status);

        var normalizedMeterNumber = request.MeterNumber.Trim();
        var (zone, owner) = await ValidateZoneOwnerAndUniquenessAsync(
            normalizedMeterNumber,
            request.OwnerId,
            targetZoneId,
            excludeMeterId: existing.Id,
            cancellationToken);

        existing.MeterNumber = normalizedMeterNumber;
        existing.OwnerId = owner.Id;
        existing.ZoneId = zone.Id;
        existing.Address = request.Address.Trim();
        existing.InstalledDate = request.InstalledDate;
        existing.TariffCategory = request.TariffCategory;
        if (existing.LastReading != request.LastReading)
        {
            existing.LastReading = request.LastReading;
            existing.LastReadingAtUtc = DateTimeOffset.UtcNow;
        }

        var auditLog = AuditLogFactory.Create(
            _currentUser,
            "UpdateMeter",
            "Meter",
            existing.Code,
            $"Updated meter {existing.MeterNumber} (owner: {owner.Name}, zone: {zone.Name}).");

        _db.UpdateEntity(existing);
        _db.AddEntity(auditLog);
        await _db.SaveChangesAsync(cancellationToken);

        return MapToDto(existing, owner.Name, zone.Name);
    }

    public async Task<MeterDto> SetMeterStatusAsync(
        Guid id,
        SetMeterStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureCanManageMeters();

        if (!Enum.IsDefined(request.Status))
        {
            throw new DomainValidationException(
                "Invalid meter status.",
                new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
                {
                    ["status"] = ["Meter status must be Active, Deactivated, or Maintenance."]
                });
        }

        var existing = await _executor.FirstOrDefaultAsync(
            _db.Meters.Where(m => m.Id == id),
            cancellationToken);

        if (existing is null)
        {
            throw new ResourceNotFoundException($"Meter '{id}' was not found.");
        }

        ConcurrencyGuard.EnsureCurrent(existing.ConcurrencyToken, request.ConcurrencyToken, "Meter");

        EnsureZoneAccessForExistingMeter(existing);

        existing.Status = request.Status;

        var ownerName = await _executor.FirstOrDefaultAsync(
            _db.Users.Where(u => u.Id == existing.OwnerId).Select(u => u.Name),
            cancellationToken) ?? string.Empty;

        var zoneName = await _executor.FirstOrDefaultAsync(
            _db.Zones.Where(z => z.Id == existing.ZoneId).Select(z => z.Name),
            cancellationToken) ?? string.Empty;

        var action = request.Status == MeterStatus.Deactivated
            ? "DeactivateMeter"
            : request.Status == MeterStatus.Active
                ? "ActivateMeter"
                : "UpdateMeterStatus";

        var auditLog = AuditLogFactory.Create(
            _currentUser,
            action,
            "Meter",
            existing.Code,
            $"Changed meter {existing.MeterNumber} status to {existing.Status}.");

        _db.UpdateEntity(existing);
        _db.AddEntity(auditLog);
        await _db.SaveChangesAsync(cancellationToken);

        return MapToDto(existing, ownerName, zoneName);
    }

    public async Task<BulkOperationResultDto> BulkDeactivateAsync(
        BulkDeactivateMetersRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.Role != UserRole.ZoneAdmin ||
            _currentUser.ZoneId is not Guid zoneId || zoneId == Guid.Empty)
        {
            throw new ForbiddenAccessException("A zone administrator assigned to a zone is required.");
        }

        var ids = (request.MeterIds ?? []).Distinct().ToArray();
        if (ids.Length == 0 || ids.Contains(Guid.Empty))
        {
            throw new DomainValidationException(
                "Invalid meter IDs.",
                new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
                {
                    ["meterIds"] = ["Provide at least one meter ID. IDs must be non-empty GUIDs."]
                });
        }

        var meters = await _executor.ToListAsync(
            _db.Meters.Where(m => m.ZoneId == zoneId && ids.Contains(m.Id)),
            cancellationToken);

        if (meters.Count != ids.Length)
        {
            throw new ForbiddenAccessException("Every meter must exist in your assigned zone.");
        }

        var updatedIds = new List<Guid>();
        foreach (var meter in meters.Where(m => m.Status != MeterStatus.Deactivated))
        {
            meter.Status = MeterStatus.Deactivated;
            _db.UpdateEntity(meter);
            updatedIds.Add(meter.Id);
            _db.AddEntity(AuditLogFactory.Create(
                _currentUser,
                "DeactivateMeter",
                "Meter",
                meter.Code,
                $"Changed meter {meter.MeterNumber} status to Deactivated through bulk deactivation."));
        }

        if (updatedIds.Count > 0)
        {
            await _db.SaveChangesAsync(cancellationToken);
        }

        return new BulkOperationResultDto(updatedIds.Count, updatedIds, meters.Count - updatedIds.Count);
    }

    public async Task<CsvImportValidationResult> ValidateImportAsync(
        CsvImportValidationRequest<MeterCsvRow> request,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.Role != UserRole.ZoneAdmin ||
            _currentUser.ZoneId is not Guid zoneId || zoneId == Guid.Empty)
        {
            throw new ForbiddenAccessException("A zone administrator assigned to a zone is required.");
        }

        var zone = await _executor.FirstOrDefaultAsync(_db.Zones.Where(z => z.Id == zoneId), cancellationToken)
            ?? throw new ResourceNotFoundException("Your assigned zone was not found.");
        var rows = request.Rows ?? [];
        if (rows.Count == 0)
        {
            return new CsvImportValidationResult([new(1, "CSV", "Add at least one data row below the header.")]);
        }

        var duplicateNumbers = rows
            .Select(row => row?.MeterNumber?.Trim())
            .OfType<string>()
            .Where(number => number.Length > 0)
            .GroupBy(number => number, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Skip(1).Any())
            .Select(group => group.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var errors = new List<CsvImportValidationError>();
        for (var i = 0; i < rows.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var row = rows[i] ?? new MeterCsvRow();
            var rowNumber = i + 2;
            var fieldErrors = ValidateMeterCsvFields(row, out var meterRequest);
            foreach (var (column, messages) in fieldErrors)
            {
                errors.AddRange(messages.Select(message => new CsvImportValidationError(rowNumber, column, message)));
            }

            if (zone.Status != ZoneStatus.Active)
            {
                errors.Add(new(rowNumber, "zoneId", "Meters can only be assigned to an active zone."));
            }

            if (!fieldErrors.ContainsKey("ownerId"))
            {
                var owner = await _executor.FirstOrDefaultAsync(
                    _db.Users.Where(u => u.Id == meterRequest.OwnerId && u.ZoneId == zoneId), cancellationToken);
                var ownerError = owner is null
                    ? "Owner must exist in your assigned zone."
                    : GetMeterOwnerError(owner, zoneId);
                if (ownerError is not null)
                {
                    errors.Add(new(rowNumber, "ownerId", ownerError));
                }
            }

            var number = row.MeterNumber?.Trim() ?? string.Empty;
            if (duplicateNumbers.Contains(number))
            {
                errors.Add(new(rowNumber, "meterNumber", "This meter number appears more than once in the file."));
            }
            if (!fieldErrors.ContainsKey("meterNumber") && await MeterNumberExistsAsync(number, null, cancellationToken))
            {
                errors.Add(new(rowNumber, "meterNumber", "A meter with this number already exists."));
            }
        }

        return new CsvImportValidationResult(errors);
    }

    private static Dictionary<string, string[]> ValidateMeterCsvFields(MeterCsvRow row, out CreateMeterRequest request)
    {
        var ownerParsed = Guid.TryParse(row.OwnerId, out var ownerId);
        var dateParsed = DateOnly.TryParseExact(
            row.InstalledDate?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var installedDate);
        var tariff = TariffCategory.Residential;
        var tariffParsed = string.IsNullOrWhiteSpace(row.TariffCategory) ||
            Enum.TryParse(row.TariffCategory, ignoreCase: true, out tariff);
        var status = MeterStatus.Active;
        var statusParsed = string.IsNullOrWhiteSpace(row.Status) ||
            Enum.TryParse(row.Status, ignoreCase: true, out status);
        var lastReading = 0m;
        var readingParsed = string.IsNullOrWhiteSpace(row.LastReading) ||
            decimal.TryParse(row.LastReading.Trim(), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out lastReading);

        var errors = GetMeterFieldErrors(row.MeterNumber, ownerId, row.Address, installedDate, tariff, lastReading, status);
        if (!ownerParsed && !string.IsNullOrWhiteSpace(row.OwnerId))
            errors["ownerId"] = ["Owner ID must be a GUID."];
        if (!dateParsed && !string.IsNullOrWhiteSpace(row.InstalledDate))
            errors["installedDate"] = ["Installation date must use YYYY-MM-DD."];
        if (!tariffParsed)
            errors["tariffCategory"] = ["Tariff category is invalid."];
        if (!statusParsed)
            errors["status"] = ["Meter status is invalid."];
        if (!readingParsed)
            errors["lastReading"] = ["Last reading must be a number."];

        request = new CreateMeterRequest(row.MeterNumber ?? string.Empty, ownerId, null,
            row.Address ?? string.Empty, installedDate, tariff, lastReading, status);
        return errors;
    }

    public async Task<CsvImportResult> ImportCsvAsync(
        CsvImportValidationRequest<MeterCsvRow> request,
        CancellationToken cancellationToken = default)
    {
        var validation = await ValidateImportAsync(request, cancellationToken);
        var invalidRows = validation.Errors.Select(error => error.Row).ToHashSet();
        var rows = request.Rows ?? [];
        var accepted = new List<CreateMeterRequest>(rows.Count - invalidRows.Count);

        for (var index = 0; index < rows.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (rows[index] is not { } row || invalidRows.Contains(index + 2)) continue;

            ValidateMeterCsvFields(row, out var meterRequest);
            accepted.Add(meterRequest with { ZoneId = null });
        }

        var importedCount = accepted.Count == 0
            ? 0
            : (await ImportMetersAsync(new BatchImportMetersRequest(accepted), cancellationToken)).ImportedCount;

        return new CsvImportResult(importedCount, rows.Count - importedCount);
    }

    public async Task<BatchImportResultDto<MeterDto>> ImportMetersAsync(
        BatchImportMetersRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureCanManageMeters();

        var items = request.Items ?? [];
        if (items.Count == 0)
        {
            throw new DomainValidationException(
                "At least one meter row is required for import.",
                new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
                {
                    ["items"] = ["Import batch cannot be empty."]
                });
        }

        var errors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        var seenMeterNumbers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var prepared = new List<(CreateMeterRequest Item, Zone Zone, User Owner)>(items.Count);

        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var prefix = $"items[{i}]";

            Guid targetZoneId;
            try
            {
                targetZoneId = ResolveTargetZoneId(item.ZoneId);
            }
            catch (DomainValidationException)
            {
                errors[$"{prefix}.zoneId"] = ["Zone is required."];
                continue;
            }

            try
            {
                ValidateMeterFields(
                    item.MeterNumber,
                    item.OwnerId,
                    item.Address,
                    item.InstalledDate,
                    item.TariffCategory,
                    item.LastReading,
                    item.Status);
            }
            catch (DomainValidationException ex)
            {
                foreach (var kvp in ex.Errors)
                {
                    errors[$"{prefix}.{kvp.Key}"] = kvp.Value;
                }
                continue;
            }

            var normalizedNumber = item.MeterNumber.Trim();
            if (!seenMeterNumbers.Add(normalizedNumber))
            {
                errors[$"{prefix}.meterNumber"] = [$"Duplicate meter number '{normalizedNumber}' in import batch."];
                continue;
            }

            try
            {
                var (zone, owner) = await ValidateZoneOwnerAndUniquenessAsync(
                    normalizedNumber,
                    item.OwnerId,
                    targetZoneId,
                    excludeMeterId: null,
                    cancellationToken);

                prepared.Add((item, zone, owner));
            }
            catch (ResourceNotFoundException ex)
            {
                errors[prefix] = [ex.Message];
            }
            catch (DomainValidationException ex)
            {
                foreach (var kvp in ex.Errors)
                {
                    errors[$"{prefix}.{kvp.Key}"] = kvp.Value;
                }
            }
        }

        if (errors.Count > 0)
        {
            throw new DomainValidationException("One or more meter import rows failed validation.", errors);
        }

        var now = DateTimeOffset.UtcNow;
        var results = new List<MeterDto>(prepared.Count);
        await _db.ExecuteInTransactionAsync(async ct =>
        {
            var codes = await _db.AllocateDisplayCodesAsync("M", 3, prepared.Count, ct);
            foreach (var (item, zone, owner) in prepared)
            {
                var meter = new Meter(Guid.NewGuid())
                {
                    Code = codes[results.Count],
                    MeterNumber = item.MeterNumber.Trim(),
                    OwnerId = owner.Id,
                    ZoneId = zone.Id,
                    Address = item.Address.Trim(),
                    Status = item.Status,
                    LastReading = item.LastReading,
                    LastReadingAtUtc = item.LastReading > 0 ? now : null,
                    InstalledDate = item.InstalledDate,
                    TariffCategory = item.TariffCategory
                };

                _db.AddEntity(meter);
                results.Add(MapToDto(meter, owner.Name, zone.Name));
            }

            var auditLog = AuditLogFactory.Create(
                _currentUser,
                "ImportMeters",
                "Meter",
                results.Count.ToString(),
                $"Imported {results.Count} meter(s) via batch import.");

            _db.AddEntity(auditLog);
            await _db.SaveChangesAsync(ct);
        }, cancellationToken);

        return new BatchImportResultDto<MeterDto>(results.Count, results);
    }

    private void EnsureCanManageMeters()
    {
        if (!_currentUser.IsAuthenticated ||
            (_currentUser.Role != UserRole.ZoneAdmin && _currentUser.Role != UserRole.EnterpriseAdmin))
        {
            throw new ForbiddenAccessException("Only Zone or Enterprise administrators can manage meters.");
        }
    }

    private void EnsureZoneAccessForExistingMeter(Meter meter)
    {
        if (_currentUser.Role == UserRole.ZoneAdmin &&
            (!_currentUser.ZoneId.HasValue || meter.ZoneId != _currentUser.ZoneId.Value))
        {
            throw new ForbiddenAccessException("Zone administrators can only modify meters in their assigned zone.");
        }
    }

    private Guid ResolveTargetZoneId(Guid? requestedZoneId)
    {
        if (_currentUser.Role == UserRole.ZoneAdmin)
        {
            if (!_currentUser.ZoneId.HasValue)
            {
                throw new ForbiddenAccessException("Zone administrator account is not assigned to a zone.");
            }

            if (requestedZoneId.HasValue && requestedZoneId.Value != _currentUser.ZoneId.Value)
            {
                throw new ForbiddenAccessException("Zone administrators can only assign meters to their own zone.");
            }

            return _currentUser.ZoneId.Value;
        }

        if (!requestedZoneId.HasValue || requestedZoneId.Value == Guid.Empty)
        {
            throw new DomainValidationException(
                "Validation failed.",
                new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
                {
                    ["zoneId"] = ["Zone is required."]
                });
        }

        return requestedZoneId.Value;
    }

    private static void ValidateMeterFields(
        string? meterNumber,
        Guid ownerId,
        string? address,
        DateOnly installedDate,
        TariffCategory tariffCategory,
        decimal lastReading,
        MeterStatus status)
    {
        var errors = GetMeterFieldErrors(meterNumber, ownerId, address, installedDate, tariffCategory, lastReading, status);
        if (errors.Count > 0)
        {
            throw new DomainValidationException("Meter validation failed.", errors);
        }
    }

    private static Dictionary<string, string[]> GetMeterFieldErrors(
        string? meterNumber,
        Guid ownerId,
        string? address,
        DateOnly installedDate,
        TariffCategory tariffCategory,
        decimal lastReading,
        MeterStatus status)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

        if (string.IsNullOrWhiteSpace(meterNumber))
        {
            errors["meterNumber"] = ["Meter number is required."];
        }
        else if (meterNumber.Trim().Length > 64)
        {
            errors["meterNumber"] = ["Meter number must be 64 characters or fewer."];
        }

        if (ownerId == Guid.Empty)
        {
            errors["ownerId"] = ["Owner is required."];
        }

        if (string.IsNullOrWhiteSpace(address))
        {
            errors["address"] = ["Installation address is required."];
        }
        else if (address.Trim().Length > 300)
        {
            errors["address"] = ["Installation address must be 300 characters or fewer."];
        }

        if (installedDate == default)
        {
            errors["installedDate"] = ["Installed date is required."];
        }

        if (!Enum.IsDefined(tariffCategory))
        {
            errors["tariffCategory"] = ["Tariff category is invalid."];
        }

        if (lastReading < 0m)
        {
            errors["lastReading"] = ["Last reading cannot be negative."];
        }

        if (!Enum.IsDefined(status))
        {
            errors["status"] = ["Meter status is invalid."];
        }

        return errors;
    }

    private async Task<(Zone Zone, User Owner)> ValidateZoneOwnerAndUniquenessAsync(
        string normalizedMeterNumber,
        Guid ownerId,
        Guid zoneId,
        Guid? excludeMeterId,
        CancellationToken cancellationToken)
    {
        var zone = await _executor.FirstOrDefaultAsync(
            _db.Zones.Where(z => z.Id == zoneId),
            cancellationToken);

        if (zone is null)
        {
            throw new ResourceNotFoundException($"Zone '{zoneId}' was not found.");
        }

        var owner = await _executor.FirstOrDefaultAsync(
            _db.Users.Where(u => u.Id == ownerId),
            cancellationToken);

        if (owner is null)
        {
            throw new ResourceNotFoundException($"Owner '{ownerId}' was not found.");
        }

        var errors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

        if (zone.Status != ZoneStatus.Active)
        {
            errors["zoneId"] = ["Meters can only be assigned to an active zone."];
        }

        var ownerError = GetMeterOwnerError(owner, zone.Id);
        if (ownerError is not null)
        {
            errors["ownerId"] = [ownerError];
        }

        if (await MeterNumberExistsAsync(normalizedMeterNumber, excludeMeterId, cancellationToken))
        {
            errors["meterNumber"] = [$"A meter with number '{normalizedMeterNumber}' already exists."];
        }

        if (errors.Count > 0)
        {
            throw new DomainValidationException("Meter business rules validation failed.", errors);
        }

        return (zone, owner);
    }

    private static string? GetMeterOwnerError(User owner, Guid zoneId)
    {
        if (owner.Role != UserRole.EndUser)
            return "Meter owner must be a customer (EndUser) account.";
        if (owner.Status != UserStatus.Active)
            return "Meters cannot be assigned to a deactivated customer.";
        return owner.ZoneId != zoneId ? "Meter owner must belong to the same zone as the meter." : null;
    }

    private Task<bool> MeterNumberExistsAsync(string normalizedNumber, Guid? excludeMeterId, CancellationToken cancellationToken)
    {
        var loweredNumber = normalizedNumber.ToLowerInvariant();
        return _executor.AnyAsync(
            _db.Meters.Where(m =>
                m.MeterNumber.ToLower() == loweredNumber &&
                (!excludeMeterId.HasValue || m.Id != excludeMeterId.Value)),
            cancellationToken);
    }

    private static MeterDto MapToDto(Meter meter, string ownerName, string zoneName) =>
        new(
            meter.Id,
            meter.Code,
            meter.MeterNumber,
            meter.OwnerId,
            ownerName,
            meter.ZoneId,
            zoneName,
            meter.Address,
            meter.Status,
            meter.LastReading,
            meter.LastReadingAtUtc,
            meter.InstalledDate,
            meter.TariffCategory,
            meter.ConcurrencyToken);
}
