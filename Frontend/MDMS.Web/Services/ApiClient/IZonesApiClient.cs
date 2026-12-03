using MDMS.Web.Models.Api;

namespace MDMS.Web.Services.ApiClient;

public interface IZonesApiClient
{
    Task<ApiResult<PagedResultDto<ZoneDto>>> GetZonesAsync(
        int page,
        int pageSize,
        string? search,
        string? status,
        string? sortBy = null,
        string sortDirection = "asc",
        CancellationToken cancellationToken = default);

    Task<ApiResult<ZoneDetailsApiDto>> GetZoneAsync(Guid id, CancellationToken cancellationToken = default);
}
