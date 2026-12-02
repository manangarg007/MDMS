using MDMS.Web.Models.Api;

namespace MDMS.Web.Services.ApiClient;

public interface ICustomersApiClient
{
    Task<PagedResultDto<CustomerApiDto>> GetCustomersAsync(
        CustomerQueryRequest? query = null,
        CancellationToken cancellationToken = default);

    Task<CustomerDetailsApiDto?> GetCustomerByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}

public sealed class CustomersApiClient : MdmsApiClientBase, ICustomersApiClient
{
    public CustomersApiClient(HttpClient httpClient, ILogger<CustomersApiClient> logger)
        : base(httpClient, logger)
    {
    }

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
}
