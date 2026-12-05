using MDMS.Application.Common.Models;

namespace MDMS.Application.UseCases.Reports;

internal readonly record struct ConsumptionSample(
    Guid MeterId, DateTimeOffset TimestampUtc, decimal Consumption, string? Notes);

internal static class ConsumptionBuckets
{
    internal static bool IsHourlySnapshot(string? notes) =>
        string.Equals(notes, "Hourly interval snapshot", StringComparison.OrdinalIgnoreCase);

    internal static IReadOnlyList<ChartSeriesPointDto> Aggregate(
        IEnumerable<ConsumptionSample> readings, ChartTimeRange range, DateOnly start) =>
        Aggregate(SelectReadings(readings, range).Select(r => (r.TimestampUtc, r.Consumption)), range, start);

    private static IEnumerable<ConsumptionSample> SelectReadings(
        IEnumerable<ConsumptionSample> points, ChartTimeRange range)
    {
        // Daily totals have no hourly breakdown. Longer periods prefer the daily total
        // for a meter-day when it exists, so hourly snapshots do not double-count it.
        if (range == ChartTimeRange.Day)
            return points.Where(r => IsHourlySnapshot(r.Notes));

        return points.GroupBy(r => (r.MeterId, r.TimestampUtc.UtcDateTime.Date)).SelectMany(group =>
        {
            var daily = group.Where(r => !IsHourlySnapshot(r.Notes)).ToArray();
            return daily.Length > 0 ? daily : group.AsEnumerable();
        });
    }

    internal static IReadOnlyList<ChartSeriesPointDto> Aggregate(
        IEnumerable<(DateTimeOffset TimestampUtc, decimal Consumption)> readings, ChartTimeRange range, DateOnly start)
    {
        return range switch
        {
            ChartTimeRange.Day => Sum(readings, reading => reading.UtcDateTime.Hour, 24, hour => $"{hour:D2}:00"),
            ChartTimeRange.Week => Sum(readings,
                reading => DateOnly.FromDateTime(reading.UtcDateTime).DayNumber - start.DayNumber,
                7, day => start.AddDays(day).ToString("ddd")),
            ChartTimeRange.Month => Sum(readings, reading => (reading.UtcDateTime.Day - 1) / 7, 5, week => $"Week {week + 1}"),
            ChartTimeRange.Year => Sum(readings, reading => reading.UtcDateTime.Month - 1, 12,
                month => new DateTime(2000, month + 1, 1).ToString("MMM")),
            _ => throw new ArgumentOutOfRangeException(nameof(range))
        };
    }

    private static ChartSeriesPointDto[] Sum(
        IEnumerable<(DateTimeOffset TimestampUtc, decimal Consumption)> readings,
        Func<DateTimeOffset, int> bucketIndex, int count, Func<int, string> label)
    {
        var totals = new decimal[count];
        foreach (var reading in readings)
        {
            var index = bucketIndex(reading.TimestampUtc);
            if (index >= 0 && index < count)
                totals[index] += reading.Consumption;
        }

        return totals.Select((total, index) => new ChartSeriesPointDto(label(index), total)).ToArray();
    }
}
