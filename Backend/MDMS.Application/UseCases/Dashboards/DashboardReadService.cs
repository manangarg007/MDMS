using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using MDMS.Application.UseCases.Reports;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;

namespace MDMS.Application.UseCases.Dashboards;

public sealed class DashboardReadService : IDashboardReadService
{
    private readonly IApplicationDbContext _db;
    private readonly IAsyncQueryableExecutor _executor;

    public DashboardReadService(IApplicationDbContext db, IAsyncQueryableExecutor executor)
    {
        _db = db;
        _executor = executor;
    }

    public async Task<EndUserDashboardDto?> GetEndUserDashboardAsync(
        Guid userId, ChartTimeRange range = ChartTimeRange.Month, CancellationToken cancellationToken = default)
    {
        var user = await _executor.FirstOrDefaultAsync(_db.Users
            .Where(u => u.Id == userId && u.Role == UserRole.EndUser)
            .Select(u => new { u.Id, u.Name, ZoneName = u.Zone != null ? u.Zone.Name : string.Empty }), cancellationToken);
        if (user is null) return null;

        var meters = await _executor.ToListAsync(_db.Meters
            .Where(m => m.OwnerId == userId)
            .OrderBy(m => m.Code)
            .Select(m => new { m.Id, m.MeterNumber }), cancellationToken);
        var meterIds = meters.Select(m => m.Id).ToArray();
        var now = DateTimeOffset.UtcNow;
        var monthStart = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);

        var latestReading = meterIds.Length == 0
            ? null
            : await _executor.FirstOrDefaultAsync(_db.MeterReadings
                .Where(r => meterIds.Contains(r.MeterId))
                .OrderByDescending(r => r.ReadingTimestampUtc)
                .Select(r => (DateTimeOffset?)r.ReadingTimestampUtc), cancellationToken);

        var trend = await GetTrendAsync(meterIds, range, now, cancellationToken);
        var monthConsumption = await GetConsumptionAsync(meterIds, monthStart, monthStart.AddMonths(1), cancellationToken);

        var bills = await _executor.ToListAsync(_db.Bills
            .Where(b => b.UserId == userId)
            .OrderByDescending(b => b.BillingMonth)
            .Select(b => new { b.BillingMonth, b.Amount, b.Status, b.DueDate, b.PaidDate }), cancellationToken);
        // The current-month dashboard card must never display an older bill as this month's bill.
        var currentBill = bills.FirstOrDefault(b => b.BillingMonth == $"{now.Year:D4}-{now.Month:D2}");
        var lastPayment = bills
            .Where(b => b.Status == BillStatus.Paid)
            .OrderByDescending(b => b.PaidDate)
            .FirstOrDefault();
        var outstanding = bills.Where(b => b.Status is BillStatus.Pending or BillStatus.Overdue or BillStatus.Unpaid).Sum(b => b.Amount);

        return new EndUserDashboardDto(
            user.Id,
            user.Name,
            user.ZoneName,
            meters.FirstOrDefault()?.MeterNumber ?? string.Empty,
            latestReading,
            monthConsumption,
            currentBill?.Amount ?? 0m,
            currentBill?.DueDate,
            outstanding,
            lastPayment?.Amount,
            lastPayment?.PaidDate,
            trend);
    }

    public async Task<ZoneDashboardDto?> GetZoneDashboardAsync(
        Guid zoneId, ChartTimeRange range = ChartTimeRange.Month, CancellationToken cancellationToken = default)
    {
        var zone = await _executor.FirstOrDefaultAsync(_db.Zones
            .Where(z => z.Id == zoneId)
            .Select(z => new { z.Id, z.Code, z.Name, z.Location }), cancellationToken);
        if (zone is null) return null;

        var meters = await _executor.ToListAsync(_db.Meters
            .Where(m => m.ZoneId == zoneId)
            .Select(m => new { m.Id, m.Status }), cancellationToken);
        var meterIds = meters.Select(m => m.Id).ToArray();
        var now = DateTimeOffset.UtcNow;
        var monthStart = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);
        var previousMonth = monthStart.AddMonths(-1);
        var currentConsumption = await GetConsumptionAsync(meterIds, monthStart, monthStart.AddMonths(1), cancellationToken);
        var previousConsumption = await GetConsumptionAsync(meterIds, previousMonth, monthStart, cancellationToken);
        var customerCount = await _executor.CountAsync(_db.Users
            .Where(u => u.ZoneId == zoneId && u.Role == UserRole.EndUser), cancellationToken);
        var pendingAlerts = await _executor.CountAsync(_db.Alerts
            .Where(a => a.ZoneId == zoneId && a.Status != AlertStatus.Resolved), cancellationToken);
        var pendingStatusAlerts = await _executor.CountAsync(_db.Alerts
            .Where(a => a.ZoneId == zoneId && a.Status == AlertStatus.Pending), cancellationToken);
        var criticalAlerts = await _executor.CountAsync(_db.Alerts
            .Where(a => a.ZoneId == zoneId && a.Severity == AlertSeverity.Critical && a.Status != AlertStatus.Resolved), cancellationToken);
        var tamperedMeters = await _executor.CountAsync(OpenTamperAlerts()
            .Where(a => a.ZoneId == zoneId).Select(a => a.MeterId).Distinct(), cancellationToken);
        var recentAlerts = await _executor.ToListAsync(_db.Alerts
            .Where(a => a.ZoneId == zoneId)
            .OrderByDescending(a => a.CreatedAtUtc)
            .Take(5)
            .Select(a => new AlertDto(a.Id, a.Code, a.ZoneId, a.Zone.Name, a.MeterId,
                a.Meter != null ? a.Meter.MeterNumber : null, a.Title, a.Message, a.Severity,
                a.Status, a.CreatedAtUtc, a.AcknowledgedAtUtc, a.ResolvedAtUtc, a.ConcurrencyToken)), cancellationToken);

        return new ZoneDashboardDto(
            zone.Id, zone.Code, zone.Name, zone.Location,
            meters.Count(m => m.Status == MeterStatus.Active), meters.Count, customerCount,
            meters.Count == 0 ? 0m : currentConsumption / meters.Count,
            currentConsumption, previousConsumption, pendingAlerts,
            await GetTrendAsync(meterIds, range, now, cancellationToken), recentAlerts,
            meters.Count(m => m.Status == MeterStatus.Maintenance),
            meters.Count(m => m.Status == MeterStatus.Deactivated), pendingStatusAlerts, tamperedMeters, criticalAlerts);
    }

    public Task<EnterpriseDashboardDto> GetEnterpriseDashboardAsync(
        int? userBreakdownYear = null, CancellationToken cancellationToken = default) =>
        GetEnterpriseDashboardAsync(userBreakdownYear, ChartTimeRange.Month, cancellationToken);

    public async Task<EnterpriseDashboardDto> GetEnterpriseDashboardAsync(
        int? userBreakdownYear, ChartTimeRange range, CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;
        var year = userBreakdownYear ?? now.Year;
        var monthStart = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);
        var yearStart = new DateTimeOffset(year, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var zones = await _executor.ToListAsync(_db.Zones
            .OrderBy(z => z.Code)
            .Select(z => new
            {
                z.Id,
                z.Code,
                z.Name,
                z.Status,
                z.Latitude,
                z.Longitude,
                MeterCount = z.Meters.Count,
                UserCount = z.Users.Count(u => u.Role == UserRole.EndUser),
                ActiveMeters = z.Meters.Count(m => m.Status == MeterStatus.Active)
            }), cancellationToken);

        var monthEnd = monthStart.AddMonths(1);
        var yearEnd = yearStart.AddYears(1);
        var rangeStart = GetRangeStart(now, range);
        var zoneTotals = await _executor.ToListAsync(WithoutHourlySnapshots(_db.MeterReadings)
            .Where(r => (r.ReadingTimestampUtc >= monthStart && r.ReadingTimestampUtc < monthEnd) ||
                        (r.ReadingTimestampUtc >= yearStart && r.ReadingTimestampUtc < yearEnd))
            .GroupBy(r => r.Meter.ZoneId)
            .Select(g => new
            {
                ZoneId = g.Key,
                Month = g.Sum(r => r.ReadingTimestampUtc >= monthStart && r.ReadingTimestampUtc < monthEnd ? r.Consumption : 0m),
                Year = g.Sum(r => r.ReadingTimestampUtc >= yearStart && r.ReadingTimestampUtc < yearEnd ? r.Consumption : 0m)
            }), cancellationToken);
        var totalsByZone = zoneTotals.ToDictionary(row => row.ZoneId);
        var rangeReadings = _db.MeterReadings.Where(r => r.ReadingTimestampUtc >= rangeStart && r.ReadingTimestampUtc <= now);
        if (range != ChartTimeRange.Day)
            rangeReadings = WithoutHourlySnapshots(rangeReadings);
        var rangeTotals = await _executor.ToListAsync(rangeReadings
            .GroupBy(r => new
            {
                r.Meter.ZoneId,
                IsInterval = range == ChartTimeRange.Day && (r.Source == MeterReading.LiveSimulationSource ||
                    r.Source == "WorkerSimulation" || (r.Notes != null && r.Notes.ToLower() == HourlySnapshotNote))
            })
            .Select(g => new { g.Key.ZoneId, g.Key.IsInterval, Total = g.Sum(r => r.Consumption) }), cancellationToken);
        var rangeByZone = rangeTotals.GroupBy(row => row.ZoneId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(row => row.IsInterval).First().Total);
        var tamperCounts = await _executor.ToListAsync(OpenTamperAlerts()
            .Select(a => new { a.ZoneId, a.MeterId }).Distinct()
            .GroupBy(a => a.ZoneId).Select(g => new { ZoneId = g.Key, Count = g.Count() }), cancellationToken);
        var tamperByZone = tamperCounts.ToDictionary(row => row.ZoneId, row => row.Count);

        var openCriticalAlertsByZone = await _executor.ToListAsync(_db.Alerts
            .Where(a => a.Severity == AlertSeverity.Critical && a.Status != AlertStatus.Resolved)
            .Select(a => new
            {
                a.ZoneId,
                a.RuleType,
                a.Title
            }), cancellationToken);
        var criticalByZone = openCriticalAlertsByZone
            .GroupBy(alert => alert.ZoneId)
            .ToDictionary(g => g.Key, g => g.Count());
        var criticalRulesByZone = openCriticalAlertsByZone
            .GroupBy(alert => alert.ZoneId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g
                .GroupBy(alert => alert.RuleType?.ToString() ?? alert.Title)
                .OrderByDescending(rule => rule.Count())
                .ThenBy(rule => rule.Key)
                .Take(3)
                .Select(rule => rule.Key)
                .ToArray());

        var summaries = zones.Select(z =>
        {
            var totals = totalsByZone.GetValueOrDefault(z.Id);
            var monthTotal = totals?.Month ?? 0m;
            return new ZoneConsumptionSummaryDto(
                z.Id,
                z.Code,
                z.Name,
                z.MeterCount == 0 ? 0m : monthTotal / z.MeterCount,
                monthTotal,
                z.MeterCount,
                z.Latitude,
                z.Longitude,
                z.UserCount,
                criticalByZone.GetValueOrDefault(z.Id),
                totals?.Year ?? 0m,
                rangeByZone.GetValueOrDefault(z.Id), z.ActiveMeters, tamperByZone.GetValueOrDefault(z.Id),
                criticalRulesByZone.GetValueOrDefault(z.Id));
        }).ToArray();

        var criticalAlerts = openCriticalAlertsByZone.Count;
        var recentCriticalAlerts = await _executor.ToListAsync(_db.Alerts
            .Where(a => a.Severity == AlertSeverity.Critical)
            .OrderByDescending(a => a.CreatedAtUtc)
            .Take(5)
            .Select(a => new AlertDto(a.Id, a.Code, a.ZoneId, a.Zone.Name, a.MeterId,
                a.Meter != null ? a.Meter.MeterNumber : null, a.Title, a.Message, a.Severity,
                a.Status, a.CreatedAtUtc, a.AcknowledgedAtUtc, a.ResolvedAtUtc, a.ConcurrencyToken)), cancellationToken);
        var activeUsers = await _executor.CountAsync(_db.Users
            .Where(u => u.Status == UserStatus.Active && u.CreatedAtUtc.Year == year), cancellationToken);
        var deactivatedUsers = await _executor.CountAsync(_db.Users
            .Where(u => u.Status == UserStatus.Deactivated && u.DeactivatedAtUtc.HasValue &&
                        u.DeactivatedAtUtc.Value.Year == year), cancellationToken);

        var allMeterIds = await _executor.ToListAsync(_db.Meters.Select(m => m.Id), cancellationToken);
        var consumptionTrend = await GetTrendAsync(allMeterIds, range, now, cancellationToken);
        var totalUsers = await _executor.CountAsync(_db.Users, cancellationToken);

        return new EnterpriseDashboardDto(
            zones.Count,
            zones.Count(z => z.Status == ZoneStatus.Active),
            allMeterIds.Count,
            criticalAlerts,
            summaries,
            recentCriticalAlerts,
            new UserStatusBreakdownDto(year, activeUsers, deactivatedUsers),
            consumptionTrend, totalUsers);
    }

    private async Task<decimal> GetConsumptionAsync(
        IReadOnlyCollection<Guid> meterIds, DateTimeOffset fromUtc, DateTimeOffset toUtc,
        CancellationToken cancellationToken)
    {
        if (meterIds.Count == 0) return 0m;
        var total = await _executor.FirstOrDefaultAsync(WithoutHourlySnapshots(_db.MeterReadings)
            .Where(r => meterIds.Contains(r.MeterId) && r.ReadingTimestampUtc >= fromUtc &&
                        r.ReadingTimestampUtc < toUtc)
            .GroupBy(_ => 1).Select(g => (decimal?)g.Sum(r => r.Consumption)), cancellationToken);
        return total ?? 0m;
    }

    private async Task<IReadOnlyList<ChartSeriesPointDto>> GetTrendAsync(
        IReadOnlyCollection<Guid> meterIds, ChartTimeRange range, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (meterIds.Count == 0) return [];
        var fromUtc = GetRangeStart(now, range);
        var previousUtc = range switch
        {
            ChartTimeRange.Day => fromUtc.AddDays(-1),
            ChartTimeRange.Week => fromUtc.AddDays(-7),
            ChartTimeRange.Year => fromUtc.AddYears(-1),
            _ => fromUtc.AddMonths(-1)
        };
        var byHour = range == ChartTimeRange.Day;
        var readings = _db.MeterReadings
            .Where(r => meterIds.Contains(r.MeterId) && r.ReadingTimestampUtc >= previousUtc && r.ReadingTimestampUtc <= now);
        if (!byHour)
            readings = WithoutHourlySnapshots(readings);
        var totals = await _executor.ToListAsync(readings
            .GroupBy(r => new
            {
                r.ReadingTimestampUtc.Year,
                r.ReadingTimestampUtc.Month,
                r.ReadingTimestampUtc.Day,
                Hour = byHour ? r.ReadingTimestampUtc.Hour : 0,
                IsInterval = byHour && (r.Source == MeterReading.LiveSimulationSource ||
                    r.Source == "WorkerSimulation" || (r.Notes != null && r.Notes.ToLower() == HourlySnapshotNote))
            })
            .Select(g => new { g.Key.Year, g.Key.Month, g.Key.Day, g.Key.Hour, g.Key.IsInterval, Total = g.Sum(r => r.Consumption) }), cancellationToken);
        var samples = totals.GroupBy(r => (r.Year, r.Month, r.Day)).SelectMany(day =>
        {
            var hasIntervals = day.Any(r => r.IsInterval);
            return day.Where(r => r.IsInterval == hasIntervals);
        }).Select(r => (TimestampUtc: new DateTimeOffset(r.Year, r.Month, r.Day, r.Hour, 0, 0, TimeSpan.Zero), Consumption: r.Total)).ToArray();
        var current = ConsumptionBuckets.Aggregate(samples.Where(r => r.TimestampUtc >= fromUtc), range, DateOnly.FromDateTime(fromUtc.UtcDateTime));
        var previous = ConsumptionBuckets.Aggregate(samples.Where(r => r.TimestampUtc < fromUtc), range, DateOnly.FromDateTime(previousUtc.UtcDateTime));
        return current.Select((point, index) => point with { PreviousValue = previous[index].Value }).ToArray();
    }

    private IQueryable<Alert> OpenTamperAlerts() => _db.Alerts.Where(a => a.Status != AlertStatus.Resolved &&
        a.MeterId != null && (a.Title.ToLower().Contains("tamper") || a.Message.ToLower().Contains("tamper")));

    private const string HourlySnapshotNote = "hourly interval snapshot";

    private static IQueryable<MeterReading> WithoutHourlySnapshots(IQueryable<MeterReading> readings) =>
        readings.Where(r => r.Notes == null || r.Notes.ToLower() != HourlySnapshotNote);

    private static DateTimeOffset GetRangeStart(DateTimeOffset now, ChartTimeRange range) => range switch
    {
        ChartTimeRange.Day => new DateTimeOffset(now.Year, now.Month, now.Day, 0, 0, 0, TimeSpan.Zero),
        ChartTimeRange.Week => new DateTimeOffset(now.Year, now.Month, now.Day, 0, 0, 0, TimeSpan.Zero).AddDays(-6),
        ChartTimeRange.Year => new DateTimeOffset(now.Year, 1, 1, 0, 0, 0, TimeSpan.Zero),
        _ => new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero)
    };
}
