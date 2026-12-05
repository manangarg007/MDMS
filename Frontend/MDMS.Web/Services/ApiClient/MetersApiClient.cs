using MDMS.Web.Models.Api;

namespace MDMS.Web.Services.ApiClient;

public interface IMetersApiClient
{
    Task<MeterApiDto> CreateMeterAsync(CreateMeterApiRequest request, CancellationToken cancellationToken = default);

    Task<MeterApiDto> UpdateMeterAsync(Guid id, UpdateMeterApiRequest request, CancellationToken cancellationToken = default);

    Task<MeterApiDto> SetMeterStatusAsync(Guid id, SetMeterStatusApiRequest request, CancellationToken cancellationToken = default);

    Task<PagedResultDto<MeterApiDto>> GetMetersAsync(
        MeterQueryRequest? query = null,
        CancellationToken cancellationToken = default);

    Task<MeterDetailsApiDto?> GetMeterByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MeterApiDto>> ExportMetersAsync(
        MeterQueryRequest query,
        CancellationToken cancellationToken = default);

    Task<BulkOperationResultApiDto> BulkDeactivateMetersAsync(
        IReadOnlyList<Guid> meterIds,
        CancellationToken cancellationToken = default);

    Task<CsvImportValidationResultApiDto> ValidateCsvImportAsync(
        CsvImportValidationRequestApiDto<MeterCsvRowApiDto> request,
        CancellationToken cancellationToken = default);

    Task<CsvImportResultApiDto> ImportCsvAsync(
        CsvImportValidationRequestApiDto<MeterCsvRowApiDto> request,
        CancellationToken cancellationToken = default);

    Task<PagedResultDto<MeterReadingApiDto>> GetMeterReadingsAsync(
        Guid meterId,
        MeterReadingQueryRequest? query = null,
        CancellationToken cancellationToken = default);
}

public sealed class MetersApiClient : MdmsApiClientBase, IMetersApiClient
{
    public MetersApiClient(HttpClient httpClient, ILogger<MetersApiClient> logger)
        : base(httpClient, logger)
    {
    }

    public Task<MeterApiDto> CreateMeterAsync(
        CreateMeterApiRequest request,
        CancellationToken cancellationToken = default) =>
        SendAsync<CreateMeterApiRequest, MeterApiDto>(HttpMethod.Post, "api/meters", request, cancellationToken);

    public Task<MeterApiDto> UpdateMeterAsync(
        Guid id,
        UpdateMeterApiRequest request,
        CancellationToken cancellationToken = default) =>
        SendAsync<UpdateMeterApiRequest, MeterApiDto>(HttpMethod.Put, $"api/meters/{id:D}", request, cancellationToken);

    public Task<MeterApiDto> SetMeterStatusAsync(
        Guid id,
        SetMeterStatusApiRequest request,
        CancellationToken cancellationToken = default) =>
        SendAsync<SetMeterStatusApiRequest, MeterApiDto>(HttpMethod.Patch, $"api/meters/{id:D}/status", request, cancellationToken);

    public async Task<PagedResultDto<MeterApiDto>> GetMetersAsync(
        MeterQueryRequest? query = null,
        CancellationToken cancellationToken = default)
    {
        var q = query ?? new MeterQueryRequest();
        var url = BuildUrl("api/meters",
        [
            new("zoneId", q.ZoneId?.ToString()),
            new("ownerId", q.OwnerId?.ToString()),
            new("page", q.Page.ToString()),
            new("pageSize", q.PageSize.ToString()),
            new("search", q.Search),
            new("status", q.Status),
            new("tariffCategory", q.TariffCategory),
            new("sortBy", q.SortBy),
            new("sortDirection", q.SortDirection)
        ]);

        return await GetAsync<PagedResultDto<MeterApiDto>>(url, cancellationToken)
            ?? PagedResultDto<MeterApiDto>.Empty(q.Page, q.PageSize);
    }

    public async Task<MeterDetailsApiDto?> GetMeterByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return await GetAsync<MeterDetailsApiDto>($"api/meters/{id}", cancellationToken);
    }

    public async Task<IReadOnlyList<MeterApiDto>> ExportMetersAsync(
        MeterQueryRequest query,
        CancellationToken cancellationToken = default)
    {
        var url = BuildUrl("api/meters/export",
        [
            new("zoneId", query.ZoneId?.ToString()),
            new("ownerId", query.OwnerId?.ToString()),
            new("search", query.Search),
            new("status", query.Status),
            new("tariffCategory", query.TariffCategory),
            new("sortBy", query.SortBy),
            new("sortDirection", query.SortDirection)
        ]);
        return await GetAsync<IReadOnlyList<MeterApiDto>>(url, cancellationToken) ?? [];
    }

    public Task<BulkOperationResultApiDto> BulkDeactivateMetersAsync(
        IReadOnlyList<Guid> meterIds,
        CancellationToken cancellationToken = default) =>
        SendAsync<BulkDeactivateMetersApiRequest, BulkOperationResultApiDto>(
            HttpMethod.Post,
            "api/meters/bulk-deactivate",
            new BulkDeactivateMetersApiRequest(meterIds),
            cancellationToken);

    public Task<CsvImportValidationResultApiDto> ValidateCsvImportAsync(
        CsvImportValidationRequestApiDto<MeterCsvRowApiDto> request,
        CancellationToken cancellationToken = default) =>
        SendAsync<CsvImportValidationRequestApiDto<MeterCsvRowApiDto>, CsvImportValidationResultApiDto>(
            HttpMethod.Post, "api/meters/import/validate", request, cancellationToken);

    public Task<CsvImportResultApiDto> ImportCsvAsync(
        CsvImportValidationRequestApiDto<MeterCsvRowApiDto> request,
        CancellationToken cancellationToken = default) =>
        SendAsync<CsvImportValidationRequestApiDto<MeterCsvRowApiDto>, CsvImportResultApiDto>(
            HttpMethod.Post, "api/meters/import/csv", request, cancellationToken);

    public async Task<PagedResultDto<MeterReadingApiDto>> GetMeterReadingsAsync(
        Guid meterId,
        MeterReadingQueryRequest? query = null,
        CancellationToken cancellationToken = default)
    {
        var q = query ?? new MeterReadingQueryRequest();
        var url = BuildUrl($"api/meters/{meterId}/readings",
        [
            new("fromUtc", q.FromUtc?.ToString("O")),
            new("toUtc", q.ToUtc?.ToString("O")),
            new("page", q.Page.ToString()),
            new("pageSize", q.PageSize.ToString())
        ]);

        return await GetAsync<PagedResultDto<MeterReadingApiDto>>(url, cancellationToken)
            ?? PagedResultDto<MeterReadingApiDto>.Empty(q.Page, q.PageSize);
    }
}
