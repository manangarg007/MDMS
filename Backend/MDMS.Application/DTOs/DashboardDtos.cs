using MDMS.Application.Common.Models;

namespace MDMS.Application.DTOs;

public sealed record EndUserDashboardDto(
    Guid UserId,
    string CustomerName,
    string ZoneName,
    string SourceMeterNumber,
    DateTimeOffset? LastSyncedAtUtc,
    decimal CurrentConsumptionKwh,
    decimal CurrentMonthBillAmount,
    DateOnly? CurrentMonthBillDueDate,
    decimal OutstandingBalance,
    decimal? LastPaymentAmount,
    DateOnly? LastPaymentDate,
    IReadOnlyList<ChartSeriesPointDto> ConsumptionTrend);

public sealed record ZoneDashboardDto(
    Guid ZoneId,
    string ZoneCode,
    string ZoneName,
    string Location,
    int ActiveMeters,
    int TotalMeters,
    int CustomerCount,
    decimal AverageUsageKwh,
    decimal CurrentMonthConsumptionKwh,
    decimal PreviousMonthConsumptionKwh,
    int PendingAlerts,
    IReadOnlyList<ChartSeriesPointDto> ConsumptionTrend,
    IReadOnlyList<AlertDto> RecentAlerts,
    int MaintenanceMeters = 0,
    int InactiveMeters = 0,
    int PendingStatusAlerts = 0,
    int TamperedMeters = 0,
    int CriticalAlerts = 0);

public sealed record ZoneConsumptionSummaryDto(
    Guid ZoneId,
    string ZoneCode,
    string ZoneName,
    decimal AverageConsumptionKwh,
    decimal TotalConsumptionKwh,
    int MeterCount,
    double? Latitude = null,
    double? Longitude = null,
    int UserCount = 0,
    int CriticalAlerts = 0,
    decimal YearConsumptionKwh = 0m,
    decimal RangeConsumptionKwh = 0m,
    int ActiveMeters = 0,
    int TamperedMeters = 0,
    IReadOnlyList<string>? TopCriticalAlertRules = null);

public sealed record UserStatusBreakdownDto(
    int Year,
    int ActiveUsers,
    int DeactivatedUsers);

public sealed record EnterpriseDashboardDto(
    int TotalZones,
    int ActiveZones,
    int TotalMeters,
    int CriticalAlerts,
    IReadOnlyList<ZoneConsumptionSummaryDto> ZoneConsumption,
    IReadOnlyList<AlertDto> RecentCriticalAlerts,
    UserStatusBreakdownDto UserBreakdown,
    IReadOnlyList<ChartSeriesPointDto>? ConsumptionTrend = null,
    int TotalUsers = 0);
