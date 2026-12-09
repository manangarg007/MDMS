using MDMS.Application.Common.Exceptions;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using MDMS.Application.UseCases.Reports;
using MDMS.Domain.Enums;

namespace MDMS.Application.UseCases.Zones;

public sealed class ZoneMarkerReadService(
    IApplicationDbContext database, IAsyncQueryableExecutor executor, ICurrentUser currentUser) : IZoneMarkerReadService
{
    public async Task<IReadOnlyList<ZoneMarkerDto>> GetMarkersAsync(CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAuthenticated)
            throw new ForbiddenAccessException();

        var zones = currentUser.Role switch
        {
            UserRole.EnterpriseAdmin => database.Zones,
            UserRole.ZoneAdmin when currentUser.ZoneId is Guid zoneId && zoneId != Guid.Empty =>
                database.Zones.Where(zone => zone.Id == zoneId),
            _ => throw new ForbiddenAccessException()
        };
        var markers = await executor.ToListAsync(zones.OrderBy(zone => zone.Code).ThenBy(zone => zone.Id)
            .Select(zone => new
            {
                zone.Id, zone.Name, zone.Latitude, zone.Longitude,
                CustomerCount = zone.Users.Count(user => user.Role == UserRole.EndUser)
            }), cancellationToken);
        if (markers.Count == 0)
            return [];

        var ids = markers.Select(marker => marker.Id).ToArray();
        var now = DateTimeOffset.UtcNow;
        var monthStart = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);
        var monthEnd = monthStart.AddMonths(1);
        var readings = await executor.ToListAsync(database.MeterReadings
            .Where(reading => ids.Contains(reading.Meter.ZoneId) &&
                reading.ReadingTimestampUtc >= monthStart && reading.ReadingTimestampUtc < monthEnd)
            .Select(reading => new
            {
                reading.Meter.ZoneId, reading.MeterId, reading.ReadingTimestampUtc,
                reading.Consumption, reading.Notes
            }), cancellationToken);
        var firstDay = DateOnly.FromDateTime(monthStart.UtcDateTime);
        var monthlyConsumption = readings.GroupBy(reading => reading.ZoneId)
            .ToDictionary(group => group.Key, group => ConsumptionBuckets.Aggregate(
                group.Select(reading => new ConsumptionSample(
                    reading.MeterId, reading.ReadingTimestampUtc, reading.Consumption, reading.Notes)),
                ChartTimeRange.Month, firstDay).Sum(bucket => bucket.Value));

        var alerts = await executor.ToListAsync(database.Alerts
            .Where(alert => ids.Contains(alert.ZoneId) && alert.Severity == AlertSeverity.Critical &&
                alert.Status != AlertStatus.Resolved)
            .Select(alert => new
            {
                alert.ZoneId,
                alert.RuleType,
                alert.Title
            }), cancellationToken);
        var criticalCounts = alerts.GroupBy(alert => alert.ZoneId)
            .ToDictionary(alertsByZone => alertsByZone.Key, alertsByZone => alertsByZone.Count());
        var criticalRules = alerts.GroupBy(alert => alert.ZoneId)
            .ToDictionary(alertsByZone => alertsByZone.Key, alertsByZone =>
            {
                var rules = alertsByZone
                    .Select(alert => alert.RuleType?.ToString() ?? alert.Title)
                    .Where(rule => !string.IsNullOrWhiteSpace(rule))
                    .GroupBy(rule => rule)
                    .OrderByDescending(rule => rule.Count())
                    .ThenBy(rule => rule.Key)
                    .Take(3)
                    .Select(rule => rule.Key)
                    .ToArray();
                return rules.Length == 0 ? null : (IReadOnlyList<string>)rules;
            });

        return markers.Select(marker => new ZoneMarkerDto(
            marker.Id, marker.Name, marker.Latitude, marker.Longitude, marker.CustomerCount,
            monthlyConsumption.GetValueOrDefault(marker.Id), criticalCounts.GetValueOrDefault(marker.Id),
            criticalRules.GetValueOrDefault(marker.Id))).ToArray();
    }
}
