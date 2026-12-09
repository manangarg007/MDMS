using MDMS.Application.Common.Interfaces;
using MDMS.Application.DTOs;
using MDMS.Domain.Enums;
using MDMS.Domain.Entities;

namespace MDMS.Application.UseCases.Alerts;

public sealed class AutomaticAlertEngine(
    IApplicationDbContext db,
    IAsyncQueryableExecutor executor,
    IOpenAlertStore openAlerts,
    INotificationService notifications)
{
    public async Task EvaluateMeterAsync(Guid meterId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var meter = await executor.FirstOrDefaultAsync(
            db.Meters.Where(m => m.Id == meterId && m.Status == MeterStatus.Active), cancellationToken);
        if (meter is null) return;

        var thresholds = await executor.FirstOrDefaultAsync(
            db.ZoneSettings.Where(settings => settings.ZoneId == meter.ZoneId), cancellationToken);
        if (thresholds is null) return;

        var from = now.AddMinutes(-thresholds.AbnormalFrequencyMinutes);
        var readings = await executor.ToListAsync(db.MeterReadings
            .Where(r => r.MeterId == meterId && r.ReadingTimestampUtc > from && r.ReadingTimestampUtc <= now), cancellationToken);
        var inactivityCutoff = now.AddHours(-thresholds.InactiveMeterHours);
        if (readings.Count == 0 && (meter.LastReadingAtUtc == null || meter.LastReadingAtUtc <= inactivityCutoff ||
            meter.LastReadingAtUtc > now))
        {
            var lastReading = await executor.FirstOrDefaultAsync(db.MeterReadings
                .Where(r => r.MeterId == meterId && r.ReadingTimestampUtc <= from)
                .OrderByDescending(r => r.ReadingTimestampUtc), cancellationToken);
            if (lastReading is not null) readings.Add(lastReading);
        }

        var existing = await executor.ToListAsync(db.Alerts.Where(a => a.MeterId == meterId &&
            a.RuleType != null && (a.Status == AlertStatus.Open || a.Status == AlertStatus.Acknowledged)), cancellationToken);
        var candidates = AlertRules.Evaluate(meter, readings, thresholds, existing, now);
        if (candidates.Count == 0) return;

        var created = new List<Alert>();
        await db.ExecuteInTransactionAsync(async ct =>
        {
            foreach (var candidate in candidates)
            {
                var alert = candidate.CreateAlert();
                if (await openAlerts.TryInsertOpenAlertAsync(alert, ct))
                    created.Add(alert);
            }
        }, cancellationToken);

        foreach (var alert in created)
        {
            if (!alert.CustomerId.HasValue)
                continue;
            await notifications.NotifyAsync(new(alert.CustomerId.Value, NotificationEvent.AlertCreated,
                "Alert", alert.Id, alert.Title, alert.Message), cancellationToken);
        }
    }
}
