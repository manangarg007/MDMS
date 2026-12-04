using MDMS.Application.DTOs;

namespace MDMS.Application.Common.Interfaces;

public interface IMeterService
{
    Task<MeterDto> CreateMeterAsync(
        CreateMeterRequest request,
        CancellationToken cancellationToken = default);

    Task<MeterDto> UpdateMeterAsync(
        Guid id,
        UpdateMeterRequest request,
        CancellationToken cancellationToken = default);

    Task<MeterDto> SetMeterStatusAsync(
        Guid id,
        SetMeterStatusRequest request,
        CancellationToken cancellationToken = default);

    Task<BulkOperationResultDto> BulkDeactivateAsync(
        BulkDeactivateMetersRequest request,
        CancellationToken cancellationToken = default);

    Task<CsvImportValidationResult> ValidateImportAsync(
        CsvImportValidationRequest<MeterCsvRow> request,
        CancellationToken cancellationToken = default);

    Task<CsvImportResult> ImportCsvAsync(
        CsvImportValidationRequest<MeterCsvRow> request,
        CancellationToken cancellationToken = default);

    Task<BatchImportResultDto<MeterDto>> ImportMetersAsync(
        BatchImportMetersRequest request,
        CancellationToken cancellationToken = default);
}
