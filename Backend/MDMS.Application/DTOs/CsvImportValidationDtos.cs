namespace MDMS.Application.DTOs;

public sealed record CsvImportValidationRequest<T>(IReadOnlyList<T?>? Rows) where T : class;

public sealed record CsvImportValidationError(int Row, string Column, string Message);

public sealed record CsvImportValidationResult(IReadOnlyList<CsvImportValidationError> Errors);

public sealed record CsvImportResult(int ImportedCount, int SkippedCount);

public sealed record MeterCsvRow(
    string? MeterNumber = null,
    string? OwnerId = null,
    string? Address = null,
    string? InstalledDate = null,
    string? TariffCategory = null,
    string? LastReading = null,
    string? Status = null);

public sealed record CustomerCsvRow(
    string? Name = null,
    string? Email = null,
    string? Phone = null);
