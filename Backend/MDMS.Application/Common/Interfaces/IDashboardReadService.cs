using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;

namespace MDMS.Application.Common.Interfaces;

public interface IDashboardReadService
{
    Task<EndUserDashboardDto?> GetEndUserDashboardAsync(
        Guid userId,
        ChartTimeRange range = ChartTimeRange.Month,
        CancellationToken cancellationToken = default);

    Task<ZoneDashboardDto?> GetZoneDashboardAsync(
        Guid zoneId,
        ChartTimeRange range = ChartTimeRange.Month,
        CancellationToken cancellationToken = default);

    Task<EnterpriseDashboardDto> GetEnterpriseDashboardAsync(
        int? userBreakdownYear = null,
        CancellationToken cancellationToken = default);

    Task<EnterpriseDashboardDto> GetEnterpriseDashboardAsync(
        int? userBreakdownYear,
        ChartTimeRange range,
        CancellationToken cancellationToken = default);
}
