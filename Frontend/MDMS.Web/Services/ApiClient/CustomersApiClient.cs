using MDMS.Web.Models.Api;

namespace MDMS.Web.Services.ApiClient;

public interface ICustomersApiClient
{
    Task<CustomerApiDto> CreateCustomerAsync(CreateCustomerApiRequest request, CancellationToken cancellationToken = default);

    Task<CustomerApiDto> UpdateCustomerAsync(Guid id, UpdateCustomerApiRequest request, CancellationToken cancellationToken = default);

    Task<CustomerApiDto> SetCustomerStatusAsync(Guid id, SetCustomerStatusApiRequest request, CancellationToken cancellationToken = default);

    Task<PagedResultDto<CustomerApiDto>> GetCustomersAsync(
        CustomerQueryRequest? query = null,
        CancellationToken cancellationToken = default);

    Task<CustomerDetailsApiDto?> GetCustomerByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<CsvImportValidationResultApiDto> ValidateCsvImportAsync(
        CsvImportValidationRequestApiDto<CustomerCsvRowApiDto> request,
        CancellationToken cancellationToken = default);

    Task<CsvImportResultApiDto> ImportCsvAsync(
        CsvImportValidationRequestApiDto<CustomerCsvRowApiDto> request,
        CancellationToken cancellationToken = default);
}

public sealed class CustomersApiClient : MdmsApiClientBase, ICustomersApiClient
{
    public CustomersApiClient(HttpClient httpClient, ILogger<CustomersApiClient> logger)
        : base(httpClient, logger)
    {
    }

    public Task<CustomerApiDto> CreateCustomerAsync(
        CreateCustomerApiRequest request,
        CancellationToken cancellationToken = default) =>
        SendAsync<CreateCustomerApiRequest, CustomerApiDto>(HttpMethod.Post, "api/customers", request, cancellationToken);

    public Task<CustomerApiDto> UpdateCustomerAsync(
        Guid id,
        UpdateCustomerApiRequest request,
        CancellationToken cancellationToken = default) =>
        SendAsync<UpdateCustomerApiRequest, CustomerApiDto>(HttpMethod.Put, $"api/customers/{id:D}", request, cancellationToken);

    public Task<CustomerApiDto> SetCustomerStatusAsync(
        Guid id,
        SetCustomerStatusApiRequest request,
        CancellationToken cancellationToken = default) =>
        SendAsync<SetCustomerStatusApiRequest, CustomerApiDto>(HttpMethod.Patch, $"api/customers/{id:D}/status", request, cancellationToken);

    public async Task<PagedResultDto<CustomerApiDto>> GetCustomersAsync(
        CustomerQueryRequest? query = null,
        CancellationToken cancellationToken = default)
    {
        var q = query ?? new CustomerQueryRequest();
        var url = BuildUrl("api/customers",
        [
            new("zoneId", q.ZoneId?.ToString()),
            new("page", q.Page.ToString()),
            new("pageSize", q.PageSize.ToString()),
            new("search", q.Search),
            new("status", q.Status),
            new("sortBy", q.SortBy),
            new("sortDirection", q.SortDirection)
        ]);

        return await GetAsync<PagedResultDto<CustomerApiDto>>(url, cancellationToken)
            ?? PagedResultDto<CustomerApiDto>.Empty(q.Page, q.PageSize);
    }

    public async Task<CustomerDetailsApiDto?> GetCustomerByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return await GetAsync<CustomerDetailsApiDto>($"api/customers/{id}", cancellationToken);
    }

    public Task<CsvImportValidationResultApiDto> ValidateCsvImportAsync(
        CsvImportValidationRequestApiDto<CustomerCsvRowApiDto> request,
        CancellationToken cancellationToken = default) =>
        SendAsync<CsvImportValidationRequestApiDto<CustomerCsvRowApiDto>, CsvImportValidationResultApiDto>(
            HttpMethod.Post, "api/customers/import/validate", request, cancellationToken);

    public Task<CsvImportResultApiDto> ImportCsvAsync(
        CsvImportValidationRequestApiDto<CustomerCsvRowApiDto> request,
        CancellationToken cancellationToken = default) =>
        SendAsync<CsvImportValidationRequestApiDto<CustomerCsvRowApiDto>, CsvImportResultApiDto>(
            HttpMethod.Post, "api/customers/import/csv", request, cancellationToken);
}
