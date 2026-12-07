using MDMS.Application.Common.Models;

namespace MDMS.Application.DTOs;

public sealed record ConsumptionReportQuery(
    DateOnly FromDate, DateOnly ToDate, ChartTimeRange Range, Guid? MeterId, Guid? ZoneId);

public sealed record ConsumptionReportDto(
    DateOnly FromDate, DateOnly ToDate, ChartTimeRange Range,
    Guid? ZoneId, string? ZoneName, Guid? MeterId, string? MeterNumber,
    IReadOnlyList<ChartSeriesPointDto> Buckets);

public sealed record ZoneDailyConsumptionDto(
    DateOnly Date, Guid ZoneId, string ZoneName, decimal ConsumptionKwh);

public sealed record ZoneMarkerDto(
    Guid Id, string Name, double? Latitude, double? Longitude,
    int CustomerCount, decimal MonthlyConsumptionKwh, int CriticalAlertCount);
