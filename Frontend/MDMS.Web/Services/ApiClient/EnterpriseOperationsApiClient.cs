using MDMS.Web.Models.Api;
using Microsoft.AspNetCore.WebUtilities;

namespace MDMS.Web.Services.ApiClient;

public sealed class EnterpriseOperationsApiClient : ApiClientBase, IEnterpriseOperationsApiClient
{
    public EnterpriseOperationsApiClient(HttpClient httpClient, ILogger<EnterpriseOperationsApiClient> logger)
        : base(httpClient, logger)
    {
    }

    public Task<ApiResult<ApiFileDownload>> DownloadAuditLogsAsync(
        string format, Guid? userId, string? status, DateTimeOffset fromUtc, DateTimeOffset toUtc,
        string? search, string? sortBy, string sortDirection, CancellationToken cancellationToken = default)
    {
        var uri = QueryHelpers.AddQueryString("api/reports/audit-logs", new Dictionary<string, string?>
        {
            ["format"] = format, ["userId"] = userId?.ToString("D"), ["status"] = status,
            ["fromUtc"] = fromUtc.ToString("O"), ["toUtc"] = toUtc.ToString("O"), ["search"] = search,
            ["sortBy"] = sortBy, ["sortDirection"] = sortDirection
        });
        return GetFileAsync(uri, "audit log export", format == "pdf" ? "application/pdf" : "text/csv",
            $"audit-logs.{format}", cancellationToken);
    }

    public Task<ApiResult<MeterDetailsApiDto>> GetMeterAsync(Guid id, CancellationToken cancellationToken = default) =>
        GetAsync<MeterDetailsApiDto>($"api/meters/{id:D}", "meter details", cancellationToken);

    public Task<ApiResult<MeterApiDto>> UpdateMeterAsync(Guid id, UpdateEnterpriseMeterApiRequest request, CancellationToken cancellationToken = default) =>
        SendJsonAsync<MeterApiDto>(HttpMethod.Put, $"api/meters/{id:D}", request, "update meter", cancellationToken);

    public Task<ApiResult<MeterApiDto>> SetMeterStatusAsync(Guid id, SetEnterpriseStatusApiRequest request, CancellationToken cancellationToken = default) =>
        SendJsonAsync<MeterApiDto>(HttpMethod.Patch, $"api/meters/{id:D}/status", request, "update meter status", cancellationToken);

    public Task<ApiResult<EnterpriseUserApiDto>> UpdateUserAsync(Guid id, UpdateEnterpriseUserApiRequest request, CancellationToken cancellationToken = default) =>
        SendJsonAsync<EnterpriseUserApiDto>(HttpMethod.Put, $"api/users/{id:D}", request, "update user", cancellationToken);

    public Task<ApiResult<EnterpriseUserApiDto>> SetUserStatusAsync(Guid id, SetEnterpriseStatusApiRequest request, CancellationToken cancellationToken = default) =>
        SendJsonAsync<EnterpriseUserApiDto>(HttpMethod.Patch, $"api/users/{id:D}/status", request, "update user status", cancellationToken);

    public Task<ApiResult<PagedResultDto<MeterApiDto>>> GetMetersAsync(
        int page, int pageSize, string? search, Guid? zoneId, string? status,
        string? sortBy, string sortDirection, CancellationToken cancellationToken = default) =>
        GetAsync<PagedResultDto<MeterApiDto>>(QueryHelpers.AddQueryString("api/meters", new Dictionary<string, string?>
        {
            ["page"] = page.ToString(), ["pageSize"] = pageSize.ToString(), ["search"] = search,
            ["zoneId"] = zoneId?.ToString("D"), ["status"] = status, ["sortBy"] = sortBy,
            ["sortDirection"] = sortDirection
        }), "enterprise meters", cancellationToken);

    public Task<ApiResult<PagedResultDto<EnterpriseUserApiDto>>> GetUsersAsync(
        int page, int pageSize, string? search, string? role, string? status,
        string? sortBy, string sortDirection, CancellationToken cancellationToken = default) =>
        GetAsync<PagedResultDto<EnterpriseUserApiDto>>(QueryHelpers.AddQueryString("api/users", new Dictionary<string, string?>
        {
            ["page"] = page.ToString(), ["pageSize"] = pageSize.ToString(), ["search"] = search,
            ["role"] = role, ["status"] = status, ["sortBy"] = sortBy, ["sortDirection"] = sortDirection
        }), "enterprise users", cancellationToken);

    public Task<ApiResult<PagedResultDto<EnterpriseAuditLogApiDto>>> GetAuditLogsAsync(
        Guid? userId, string? status, DateTimeOffset? fromUtc, DateTimeOffset? toUtc,
        int page, int pageSize, string? search, string? sortBy, string sortDirection,
        CancellationToken cancellationToken = default) =>
        GetAsync<PagedResultDto<EnterpriseAuditLogApiDto>>(QueryHelpers.AddQueryString("api/audit-logs", new Dictionary<string, string?>
        {
            ["userId"] = userId?.ToString("D"),
            ["status"] = status,
            ["fromUtc"] = fromUtc?.ToString("O"),
            ["toUtc"] = toUtc?.ToString("O"),
            ["page"] = page.ToString(),
            ["pageSize"] = pageSize.ToString(),
            ["search"] = search,
            ["sortBy"] = sortBy,
            ["sortDirection"] = sortDirection
        }), "enterprise audit logs", cancellationToken);

    public Task<ApiResult<EnterpriseSettingsApiDto>> GetEnterpriseSettingsAsync(
        CancellationToken cancellationToken = default) =>
        GetAsync<EnterpriseSettingsApiDto>("api/settings/enterprise", "enterprise settings", cancellationToken);

    public Task<ApiResult<EnterpriseSettingsApiDto>> UpdateEnterpriseSettingsAsync(
        UpdateEnterpriseSettingsApiRequest request, CancellationToken cancellationToken = default) =>
        SendJsonAsync<EnterpriseSettingsApiDto>(HttpMethod.Put, "api/settings/enterprise", request,
            "update enterprise settings", cancellationToken);
}
