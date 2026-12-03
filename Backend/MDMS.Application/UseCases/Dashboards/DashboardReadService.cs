using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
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
        var currentBill = bills.FirstOrDefault(b => b.BillingMonth == $"{now.Year:D4}-{now.Month:D2}") ?? bills.FirstOrDefault();
        var lastPayment = bills.FirstOrDefault(b => b.Status == BillStatus.Paid);
        var outstanding = bills.Where(b => b.Status is BillStatus.Pending or BillStatus.Overdue).Sum(b => b.Amount);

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
        var recentAlerts = await _executor.ToListAsync(_db.Alerts
            .Where(a => a.ZoneId == zoneId)
            .OrderByDescending(a => a.CreatedAtUtc)
            .Take(5)
            .Select(a => new AlertDto(a.Id, a.Code, a.ZoneId, a.Zone.Name, a.MeterId,
                a.Meter != null ? a.Meter.MeterNumber : null, a.Title, a.Message, a.Severity,
                a.Status, a.CreatedAtUtc, a.AcknowledgedAtUtc, a.ResolvedAtUtc)), cancellationToken);

        return new ZoneDashboardDto(
            zone.Id, zone.Code, zone.Name, zone.Location,
            meters.Count(m => m.Status == MeterStatus.Active), meters.Count, customerCount,
            meters.Count == 0 ? 0m : currentConsumption / meters.Count,
            currentConsumption, previousConsumption, pendingAlerts,
            await GetTrendAsync(meterIds, range, now, cancellationToken), recentAlerts);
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
                UserCount = z.Users.Count(u => u.Role == UserRole.EndUser)
            }), cancellationToken);
        var zoneIds = zones.Select(z => z.Id).ToArray();

        var readingsRangeStart = monthStart < yearStart ? monthStart : yearStart;
        var monthEnd = monthStart.AddMonths(1);
        var yearEnd = yearStart.AddYears(1);
        var readingsRangeEnd = monthEnd > yearEnd ? monthEnd : yearEnd;

        var zoneReadings = await _executor.ToListAsync(_db.MeterReadings
            .Where(r => zoneIds.Contains(r.Meter.ZoneId) &&
                        r.ReadingTimestampUtc >= readingsRangeStart &&
                        r.ReadingTimestampUtc < readingsRangeEnd)
            .Select(r => new { ZoneId = r.Meter.ZoneId, r.Consumption, r.ReadingTimestampUtc, r.Notes }), cancellationToken);

        var nonHourlyReadings = zoneReadings.Where(r => !IsHourlySnapshot(r.Notes)).ToArray();

        var monthConsumptionByZone = nonHourlyReadings
            .Where(r => r.ReadingTimestampUtc >= monthStart && r.ReadingTimestampUtc < monthEnd)
            .GroupBy(r => r.ZoneId)
            .ToDictionary(g => g.Key, g => g.Sum(r => r.Consumption));

        var yearConsumptionByZone = nonHourlyReadings
            .Where(r => r.ReadingTimestampUtc >= yearStart && r.ReadingTimestampUtc < yearEnd)
            .GroupBy(r => r.ZoneId)
            .ToDictionary(g => g.Key, g => g.Sum(r => r.Consumption));

        var openCriticalAlertsByZone = await _executor.ToListAsync(_db.Alerts
            .Where(a => a.Severity == AlertSeverity.Critical && a.Status != AlertStatus.Resolved)
            .Select(a => a.ZoneId), cancellationToken);
        var criticalByZone = openCriticalAlertsByZone
            .GroupBy(id => id)
            .ToDictionary(g => g.Key, g => g.Count());

        var summaries = zones.Select(z =>
        {
            var monthTotal = monthConsumptionByZone.GetValueOrDefault(z.Id);
            var yearTotal = yearConsumptionByZone.GetValueOrDefault(z.Id);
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
                yearTotal);
        }).ToArray();

        var criticalAlerts = openCriticalAlertsByZone.Count;
        var recentCriticalAlerts = await _executor.ToListAsync(_db.Alerts
            .Where(a => a.Severity == AlertSeverity.Critical)
            .OrderByDescending(a => a.CreatedAtUtc)
            .Take(5)
            .Select(a => new AlertDto(a.Id, a.Code, a.ZoneId, a.Zone.Name, a.MeterId,
                a.Meter != null ? a.Meter.MeterNumber : null, a.Title, a.Message, a.Severity,
                a.Status, a.CreatedAtUtc, a.AcknowledgedAtUtc, a.ResolvedAtUtc)), cancellationToken);
        var activeUsers = await _executor.CountAsync(_db.Users
            .Where(u => u.Status == UserStatus.Active && u.CreatedAtUtc.Year == year), cancellationToken);
        var deactivatedUsers = await _executor.CountAsync(_db.Users
            .Where(u => u.Status == UserStatus.Deactivated && u.DeactivatedAtUtc.HasValue &&
                        u.DeactivatedAtUtc.Value.Year == year), cancellationToken);

        var allMeterIds = await _executor.ToListAsync(_db.Meters.Select(m => m.Id), cancellationToken);
        var consumptionTrend = await GetTrendAsync(allMeterIds, range, now, cancellationToken);

        return new EnterpriseDashboardDto(
            zones.Count,
            zones.Count(z => z.Status == ZoneStatus.Active),
            allMeterIds.Count,
            criticalAlerts,
            summaries,
            recentCriticalAlerts,
            new UserStatusBreakdownDto(year, activeUsers, deactivatedUsers),
            consumptionTrend);
    }

    private async Task<decimal> GetConsumptionAsync(
        IReadOnlyCollection<Guid> meterIds, DateTimeOffset fromUtc, DateTimeOffset toUtc,
        CancellationToken cancellationToken)
    {
        if (meterIds.Count == 0) return 0m;
        var readings = await _executor.ToListAsync(_db.MeterReadings
            .Where(r => meterIds.Contains(r.MeterId) && r.ReadingTimestampUtc >= fromUtc &&
                        r.ReadingTimestampUtc < toUtc && (r.Notes == null || r.Notes != "Hourly interval snapshot"))
            .Select(r => r.Consumption), cancellationToken);
        return readings.Sum();
    }

    private async Task<IReadOnlyList<ChartSeriesPointDto>> GetTrendAsync(
        IReadOnlyCollection<Guid> meterIds, ChartTimeRange range, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (meterIds.Count == 0) return [];
        var fromUtc = range switch
        {
            ChartTimeRange.Day => new DateTimeOffset(now.Year, now.Month, now.Day, 0, 0, 0, TimeSpan.Zero).AddDays(-1),
            ChartTimeRange.Week => new DateTimeOffset(now.Year, now.Month, now.Day, 0, 0, 0, TimeSpan.Zero).AddDays(-6),
            ChartTimeRange.Year => new DateTimeOffset(now.Year, 1, 1, 0, 0, 0, TimeSpan.Zero),
            _ => new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero)
        };
        var points = await _executor.ToListAsync(_db.MeterReadings
            .Where(r => meterIds.Contains(r.MeterId) && r.ReadingTimestampUtc >= fromUtc && r.ReadingTimestampUtc <= now)
            .Select(r => new TrendReading(r.Consumption, r.ReadingTimestampUtc, r.Notes)), cancellationToken);

        if (range == ChartTimeRange.Day)
        {
            var date = points.Count == 0 ? now.Date : points.Max(p => p.TimestampUtc).Date;
            var day = points.Where(p => p.TimestampUtc.Date == date).ToArray();
            var hourly = day.Where(p => IsHourlySnapshot(p.Notes)).ToArray();
            var selected = hourly.Length > 0 ? hourly : day.Where(p => !IsHourlySnapshot(p.Notes)).ToArray();
            var consumptionByHour = selected
                .GroupBy(p => p.TimestampUtc.Hour)
                .ToDictionary(g => g.Key, g => g.Sum(p => p.Consumption));
            return Enumerable.Range(0, 24)
                .Select(hour => new ChartSeriesPointDto(
                    $"{hour:D2}:00",
                    consumptionByHour.GetValueOrDefault(hour)))
                .ToArray();
        }

        var daily = points.Where(p => !IsHourlySnapshot(p.Notes));
        if (range == ChartTimeRange.Week)
        {
            var consumptionByDate = daily
                .GroupBy(p => DateOnly.FromDateTime(p.TimestampUtc.UtcDateTime))
                .ToDictionary(g => g.Key, g => g.Sum(p => p.Consumption));
            return Enumerable.Range(0, 7)
                .Select(offset =>
                {
                    var date = DateOnly.FromDateTime(fromUtc.AddDays(offset).UtcDateTime);
                    return new ChartSeriesPointDto(
                        date.ToDateTime(TimeOnly.MinValue).ToString("ddd"),
                        consumptionByDate.GetValueOrDefault(date));
                })
                .ToArray();
        }

        if (range == ChartTimeRange.Year)
        {
            var consumptionByMonth = daily
                .GroupBy(p => p.TimestampUtc.Month)
                .ToDictionary(g => g.Key, g => g.Sum(p => p.Consumption));
            return Enumerable.Range(1, 12)
                .Select(month => new ChartSeriesPointDto(
                    new DateTime(2000, month, 1).ToString("MMM"),
                    consumptionByMonth.GetValueOrDefault(month)))
                .ToArray();
        }

        var consumptionByWeek = daily
            .GroupBy(p => ((p.TimestampUtc.Day - 1) / 7) + 1)
            .ToDictionary(g => g.Key, g => g.Sum(p => p.Consumption));
        return Enumerable.Range(1, 5)
            .Select(week => new ChartSeriesPointDto(
                $"Week {week}",
                consumptionByWeek.GetValueOrDefault(week)))
            .ToArray();
    }

    private static bool IsHourlySnapshot(string? notes) =>
        string.Equals(notes, "Hourly interval snapshot", StringComparison.OrdinalIgnoreCase);

    private sealed record TrendReading(decimal Consumption, DateTimeOffset TimestampUtc, string? Notes);
}
