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
    Task<ApiResult<IReadOnlyList<ZoneMarkerApiDto>>> GetMarkersAsync(CancellationToken cancellationToken = default);
    Task<ApiResult<ZoneDto>> CreateZoneAsync(CreateZoneApiRequest request, CancellationToken cancellationToken = default);
    Task<ApiResult<ZoneDto>> UpdateZoneAsync(Guid id, UpdateZoneApiRequest request, CancellationToken cancellationToken = default);
    Task<ApiResult<ZoneDto>> SetZoneStatusAsync(Guid id, SetZoneStatusApiRequest request, CancellationToken cancellationToken = default);
    Task<ApiResult<ZoneImpactApiDto>> GetDeactivationImpactAsync(Guid id, CancellationToken cancellationToken = default);
}
