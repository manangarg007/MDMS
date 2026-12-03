using MDMS.Web.Models.Api;
using Microsoft.AspNetCore.WebUtilities;

namespace MDMS.Web.Services.ApiClient;

public sealed class EnterpriseOperationsApiClient : ApiClientBase, IEnterpriseOperationsApiClient
{
    public EnterpriseOperationsApiClient(HttpClient httpClient, ILogger<EnterpriseOperationsApiClient> logger)
        : base(httpClient, logger)
    {
    }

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

}
