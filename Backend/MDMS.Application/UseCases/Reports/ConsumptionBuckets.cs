using MDMS.Application.Common.Models;

namespace MDMS.Application.UseCases.Reports;

internal static class ConsumptionBuckets
{
    internal static bool IsHourlySnapshot(string? notes) =>
        string.Equals(notes, "Hourly interval snapshot", StringComparison.OrdinalIgnoreCase);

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
