using MDMS.Application.Common.Exceptions;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using MDMS.Domain.Common;
using MDMS.Domain.Enums;

namespace MDMS.Application.UseCases.Reports;

public sealed class ConsumptionReportService(
    IApplicationDbContext database, IAsyncQueryableExecutor executor, ICurrentUser currentUser) : IConsumptionReportService
{
    public async Task<IReadOnlyList<ZoneDailyConsumptionDto>> GetZoneDailyConsumptionAsync(
        DateOnly fromDate, DateOnly toDate, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAuthenticated || currentUser.Role != UserRole.EnterpriseAdmin)
            throw new ForbiddenAccessException();
        if (fromDate > toDate || toDate.DayNumber - fromDate.DayNumber > 30)
            throw new DomainValidationException("The heat map date range must include between 1 and 31 days.");

        var zones = await executor.ToListAsync(database.Zones
            .OrderBy(zone => zone.Code)
            .Select(zone => new { zone.Id, zone.Name }), cancellationToken);
        if (zones.Count == 0) return [];

        var zoneIds = zones.Select(zone => zone.Id).ToArray();
        var fromUtc = fromDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var toUtcExclusive = toDate.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var readings = await executor.ToListAsync(database.MeterReadings
            .Where(reading => zoneIds.Contains(reading.Meter.ZoneId) &&
                              reading.ReadingTimestampUtc >= fromUtc &&
                              reading.ReadingTimestampUtc < toUtcExclusive)
            .Select(reading => new
            {
                ZoneId = reading.Meter.ZoneId,
                reading.MeterId,
                reading.ReadingTimestampUtc,
                reading.Consumption,
                reading.Notes
            }), cancellationToken);

        var byZoneAndDate = readings
            .GroupBy(reading => new
            {
                reading.ZoneId,
                reading.MeterId,
                Date = DateOnly.FromDateTime(reading.ReadingTimestampUtc.UtcDateTime)
            })
            .Select(group =>
            {
                var hasDailyReadings = group.Any(reading => !ConsumptionBuckets.IsHourlySnapshot(reading.Notes));
                return new
                {
                    group.Key.ZoneId,
                    group.Key.Date,
                    ConsumptionKwh = group
                        .Where(reading => !hasDailyReadings || !ConsumptionBuckets.IsHourlySnapshot(reading.Notes))
                        .Sum(reading => reading.Consumption)
                };
            })
            .GroupBy(item => (item.ZoneId, item.Date))
            .ToDictionary(group => group.Key, group => group.Sum(item => item.ConsumptionKwh));

        var result = new List<ZoneDailyConsumptionDto>((toDate.DayNumber - fromDate.DayNumber + 1) * zones.Count);
        for (var date = fromDate; date <= toDate; date = date.AddDays(1))
        {
            foreach (var zone in zones)
            {
                result.Add(new ZoneDailyConsumptionDto(
                    date, zone.Id, zone.Name,
                    byZoneAndDate.GetValueOrDefault((zone.Id, date))));
            }
        }

        return result;
    }

    public async Task<ConsumptionReportDto> GetConsumptionAsync(
        ConsumptionReportQuery query, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAuthenticated)
            throw new ForbiddenAccessException();

        ValidatePeriod(query);
        if (query.MeterId == Guid.Empty || query.ZoneId == Guid.Empty)
            throw new DomainValidationException("Meter and zone IDs must be non-empty GUIDs.");

        var requestedZone = query.ZoneId;
        Guid? ownerId = null;
        switch (currentUser.Role)
        {
            case UserRole.EnterpriseAdmin:
                break;
            case UserRole.ZoneAdmin when currentUser.ZoneId is Guid zoneId && zoneId != Guid.Empty:
                if (requestedZone.HasValue && requestedZone != zoneId)
                    throw new ForbiddenAccessException("Zone administrators can only report on their assigned zone.");
                requestedZone = zoneId;
                break;
            case UserRole.EndUser when currentUser.UserId is Guid userId && userId != Guid.Empty:
                if (requestedZone.HasValue && requestedZone != currentUser.ZoneId)
                    throw new ForbiddenAccessException("End users can only report on their own meters.");
                ownerId = userId;
                break;
            default:
                throw new ForbiddenAccessException();
        }

        string? meterNumber = null;
        if (query.MeterId is Guid meterId)
        {
            var meter = await executor.FirstOrDefaultAsync(database.Meters
                .Where(m => m.Id == meterId)
                .Select(m => new { m.MeterNumber, m.ZoneId, m.OwnerId }), cancellationToken);
            if (meter is null)
                throw new ResourceNotFoundException("The requested meter was not found.");
            if ((ownerId.HasValue && meter.OwnerId != ownerId) ||
                (currentUser.Role == UserRole.ZoneAdmin && meter.ZoneId != requestedZone))
                throw new ForbiddenAccessException("The requested meter is outside your report scope.");
            if (requestedZone.HasValue && meter.ZoneId != requestedZone)
                throw new DomainValidationException("The requested meter does not belong to the requested zone.");

            requestedZone = meter.ZoneId;
            meterNumber = meter.MeterNumber;
        }

        string? zoneName = null;
        if (requestedZone is Guid effectiveZone)
        {
            zoneName = await executor.FirstOrDefaultAsync(database.Zones
                .Where(zone => zone.Id == effectiveZone).Select(zone => zone.Name), cancellationToken);
            if (zoneName is null)
                throw new ResourceNotFoundException("The requested zone was not found.");
        }

        DateTimeOffset fromUtc = query.FromDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        DateTimeOffset toUtc = query.ToDate.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc);
        var readings = database.MeterReadings.Where(r =>
            r.ReadingTimestampUtc >= fromUtc && r.ReadingTimestampUtc <= toUtc);
        if (query.MeterId is Guid selectedMeter) readings = readings.Where(r => r.MeterId == selectedMeter);
        if (requestedZone is Guid selectedZone) readings = readings.Where(r => r.Meter.ZoneId == selectedZone);
        if (ownerId is Guid selectedOwner) readings = readings.Where(r => r.Meter.OwnerId == selectedOwner);

        var points = await executor.ToListAsync(readings
            .Select(r => new ConsumptionSample(r.MeterId, r.ReadingTimestampUtc, r.Consumption, r.Notes)), cancellationToken);

        return new(query.FromDate, query.ToDate, query.Range, requestedZone, zoneName, query.MeterId, meterNumber,
            ConsumptionBuckets.Aggregate(points, query.Range, query.FromDate));
    }

    private static void ValidatePeriod(ConsumptionReportQuery query)
    {
        var from = query.FromDate;
        var to = query.ToDate;
        var valid = query.Range switch
        {
            ChartTimeRange.Day => from == to,
            ChartTimeRange.Week => to.DayNumber - from.DayNumber == 6,
            ChartTimeRange.Month => from.Year == to.Year && from.Month == to.Month &&
                from.Day == 1 && to.Day == DateTime.DaysInMonth(to.Year, to.Month),
            ChartTimeRange.Year => from.Year == to.Year && from is { Month: 1, Day: 1 } &&
                to is { Month: 12, Day: 31 },
            _ => false
        };

        if (!valid)
            throw new DomainValidationException("Use one UTC date for Day, seven consecutive dates for Week, a full calendar month for Month, or a full calendar year for Year.");
    }
}
