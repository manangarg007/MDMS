using MDMS.Domain.Entities;
using MDMS.Domain.Enums;

namespace MDMS.Application.UseCases.Alerts;

/// <summary>A proposed alert. The persistence workflow assigns its ID and display code.</summary>
public sealed record AlertCandidate(
    Guid MeterId,
    Guid ZoneId,
    Guid CustomerId,
    AlertRuleType Rule,
    AlertSeverity Severity,
    decimal Value,
    decimal Threshold,
    DateTimeOffset CreatedAt,
    string Title,
    string Note)
{
    internal Alert CreateAlert()
    {
        var alert = new Alert(Guid.NewGuid(), CreatedAt)
        {
            MeterId = MeterId,
            ZoneId = ZoneId,
            CustomerId = CustomerId,
            RuleType = Rule,
            Severity = Severity,
            Status = AlertStatus.Open,
            Value = Value,
            ConsumptionValue = Rule is AlertRuleType.HighConsumption or AlertRuleType.LowConsumption ? Value : null,
            ThresholdValue = Threshold,
            Title = Title,
            Message = Note,
            Note = Note
        };
        alert.Code = $"AL-{alert.Id.ToString("N")[..29]}";
        return alert;
    }
}

public static class AlertRules
{
    /// <summary>
    /// Evaluates one active meter. Consumption uses the latest reading in the configured frequency window.
    /// The frequency window is (now - window, now]. Inactivity begins at the configured duration.
    /// </summary>
    public static IReadOnlyList<AlertCandidate> Evaluate(
        Meter meter,
        IEnumerable<MeterReading> recentReadings,
        ZoneSettings zoneThresholds,
        IEnumerable<Alert> existingAlerts,
        DateTimeOffset now)
    {
        if (meter.Status != MeterStatus.Active || zoneThresholds.ZoneId != meter.ZoneId)
            return [];

        var from = now.AddMinutes(-zoneThresholds.AbnormalFrequencyMinutes);
        var readings = recentReadings
            .Where(r => r.MeterId == meter.Id && r.ReadingTimestampUtc <= now)
            .ToArray();
        var latest = readings.MaxBy(r => (r.ReadingTimestampUtc, r.Id));
        var readingsInWindow = readings.Count(r => r.ReadingTimestampUtc > from);
        var blocked = existingAlerts
            .Where(a => a.MeterId == meter.Id && a.Status is AlertStatus.Open or AlertStatus.Acknowledged)
            .Select(a => a.RuleType)
            .ToHashSet();
        var alerts = new List<AlertCandidate>(4);

        void Add(AlertRuleType rule, AlertSeverity severity, decimal value, decimal threshold, string title, string note)
        {
            if (!blocked.Contains(rule))
                alerts.Add(new(meter.Id, meter.ZoneId, meter.OwnerId, rule, severity, value, threshold, now, title, note));
        }

        if (latest is not null && latest.ReadingTimestampUtc > from &&
            AlertRuleEvaluator.ShouldCreateAlert(latest.Consumption, zoneThresholds.HighConsumptionThreshold))
            Add(AlertRuleType.HighConsumption, AlertSeverity.Critical, latest.Consumption, zoneThresholds.HighConsumptionThreshold,
                "High consumption", $"Consumption exceeded the zone threshold for meter {meter.MeterNumber}.");
        if (latest is not null && latest.ReadingTimestampUtc > from && latest.Consumption < zoneThresholds.LowConsumptionThreshold)
            Add(AlertRuleType.LowConsumption, AlertSeverity.Warning, latest.Consumption, zoneThresholds.LowConsumptionThreshold,
                "Low consumption", $"Consumption fell below the zone threshold for meter {meter.MeterNumber}.");

        if (readingsInWindow < zoneThresholds.AbnormalFrequencyMinReadings || readingsInWindow > zoneThresholds.AbnormalFrequencyMaxReadings)
        {
            var belowMinimum = readingsInWindow < zoneThresholds.AbnormalFrequencyMinReadings;
            var threshold = belowMinimum ? zoneThresholds.AbnormalFrequencyMinReadings : zoneThresholds.AbnormalFrequencyMaxReadings;
            var limit = belowMinimum ? "minimum" : "maximum";
            Add(AlertRuleType.AbnormalReadingFrequency, AlertSeverity.Warning, readingsInWindow, threshold,
                "Abnormal reading frequency", $"Meter {meter.MeterNumber} recorded {readingsInWindow} readings within {zoneThresholds.AbnormalFrequencyMinutes} minutes. The {limit} is {threshold}.");
        }

        var lastReadingAt = meter.LastReadingAtUtc <= now ? meter.LastReadingAtUtc : null;
        if (latest is not null && (lastReadingAt is null || latest.ReadingTimestampUtc > lastReadingAt))
            lastReadingAt = latest.ReadingTimestampUtc;
        var lastActivity = lastReadingAt ?? new DateTimeOffset(meter.InstalledDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
        var inactiveFor = now - lastActivity;
        if (inactiveFor >= TimeSpan.FromHours(zoneThresholds.InactiveMeterHours))
            Add(AlertRuleType.InactiveMeter, AlertSeverity.Warning, (decimal)inactiveFor.TotalHours, zoneThresholds.InactiveMeterHours,
                "Inactive meter", $"Meter {meter.MeterNumber} has no reading within the last {zoneThresholds.InactiveMeterHours} hours.");

        return alerts;
    }
}
