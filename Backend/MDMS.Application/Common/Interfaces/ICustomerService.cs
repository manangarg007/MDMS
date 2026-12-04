using MDMS.Application.DTOs;

namespace MDMS.Application.Common.Interfaces;

public interface ICustomerService
{
    Task<CustomerDto> CreateCustomerAsync(
        CreateCustomerRequest request,
        CancellationToken cancellationToken = default);

    Task<CsvImportValidationResult> ValidateImportAsync(
        CsvImportValidationRequest<CustomerCsvRow> request,
        CancellationToken cancellationToken = default);

    Task<CsvImportResult> ImportCsvAsync(
        CsvImportValidationRequest<CustomerCsvRow> request,
        CancellationToken cancellationToken = default);

    Task<BatchImportResultDto<CustomerDto>> ImportCustomersAsync(
        BatchImportCustomersRequest request,
        CancellationToken cancellationToken = default);

    Task<CustomerDto> UpdateCustomerAsync(
        Guid id,
        UpdateCustomerRequest request,
        CancellationToken cancellationToken = default);

    Task<CustomerDto> SetCustomerStatusAsync(
        Guid id,
        SetCustomerStatusRequest request,
        CancellationToken cancellationToken = default);
}
