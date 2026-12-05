namespace MDMS.Web.Models.Api;

public sealed record CsvImportValidationRequestApiDto<T>(IReadOnlyList<T?>? Rows) where T : class;

public sealed record CsvImportValidationErrorApiDto(int Row, string Column, string Message);

public sealed record CsvImportValidationResultApiDto(IReadOnlyList<CsvImportValidationErrorApiDto> Errors);

public sealed record CsvImportResultApiDto(int ImportedCount, int SkippedCount);

public sealed record MeterCsvRowApiDto(
    string? MeterNumber = null,
    string? OwnerId = null,
    string? Address = null,
    string? InstalledDate = null,
    string? TariffCategory = null,
    string? LastReading = null,
    string? Status = null);

public sealed record CustomerCsvRowApiDto(string? Name = null, string? Email = null, string? Phone = null);

public sealed record BulkDeactivateMetersApiRequest(IReadOnlyList<Guid> MeterIds);

public sealed record BulkOperationResultApiDto(int UpdatedCount, IReadOnlyList<Guid> UpdatedIds, int SkippedCount);
