using System.Data.Common;
using System.Diagnostics;
using MDMS.Application.UseCases.Alerts;
using MDMS.Application.UseCases.Bills;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;
using MDMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MDMS.Simulator;

internal sealed class ReadingSimulator(
    IServiceScopeFactory scopeFactory,
    IOptions<SimulatorOptions> options,
    ILogger<ReadingSimulator> logger) : BackgroundService
{
    private static readonly TimeZoneInfo MeterTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        logger.LogInformation("Reading simulator started with intervals of {MinSeconds}–{MaxSeconds} seconds.",
            settings.IntervalMinSeconds, settings.IntervalMaxSeconds);

        try
        {
            var tickStartedAt = Stopwatch.GetTimestamp();
            while (!stoppingToken.IsCancellationRequested)
            {
                var interval = TimeSpan.FromSeconds(
                    Random.Shared.Next(settings.IntervalMinSeconds, settings.IntervalMaxSeconds + 1));
                var remaining = interval - Stopwatch.GetElapsedTime(tickStartedAt);
                if (remaining > TimeSpan.Zero)
                    await Task.Delay(remaining, stoppingToken);

                stoppingToken.ThrowIfCancellationRequested();
                tickStartedAt = Stopwatch.GetTimestamp();
                try
                {
                    await RunTickAsync(settings, interval, stoppingToken);
                }
                catch (Exception exception) when (!stoppingToken.IsCancellationRequested &&
                    exception is DbException or DbUpdateException)
                {
                    logger.LogWarning(exception, "Reading simulation tick failed. The simulator will retry on the next tick.");
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        finally
        {
            logger.LogInformation("Reading simulator stopped.");
        }
    }

    private async Task RunTickAsync(SimulatorOptions settings, TimeSpan interval, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var alerts = scope.ServiceProvider.GetRequiredService<AutomaticAlertEngine>();
        var bills = scope.ServiceProvider.GetRequiredService<BillNotificationScheduler>();
        var activeMeterIds = await db.Meters.Where(meter => meter.Status == MeterStatus.Active)
            .Select(meter => meter.Id)
            .ToListAsync(cancellationToken);

        var silentMeter = settings.SilenceMeter ?? SelectMeter(activeMeterIds, settings.SpikeMeter, 0.03);
        var spikeMeter = settings.SpikeMeter ?? SelectMeter(activeMeterIds, silentMeter, 0.02);
        var written = 0;
        foreach (var meterId in activeMeterIds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                if (await db.ExecuteWithMeterReadingLockAsync(meterId, async ct =>
                {
                    var added = meterId != silentMeter &&
                        await SaveReadingAsync(db, meterId, interval, meterId == spikeMeter, meterId == settings.SpikeMeter, ct);
                    await alerts.EvaluateMeterAsync(meterId, DateTimeOffset.UtcNow, ct);
                    return added;
                }, cancellationToken))
                {
                    written++;
                }
            }
            catch (DbUpdateConcurrencyException) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning("Meter {MeterId} changed during simulation. It will be checked on the next tick.", meterId);
            }
            finally
            {
                db.ChangeTracker.Clear();
            }
        }

        logger.LogInformation("Simulation tick added {ReadingCount} readings for {ActiveMeterCount} active meters.",
            written, activeMeterIds.Count);
        await bills.EvaluateAsync(DateOnly.FromDateTime(DateTime.UtcNow), cancellationToken);
    }

    private static Guid? SelectMeter(IReadOnlyList<Guid> activeMeterIds, Guid? excludedId, double probability)
    {
        if (Random.Shared.NextDouble() >= probability)
            return null;

        var candidates = activeMeterIds.Where(id => id != excludedId).ToList();
        return candidates.Count == 0 ? null : candidates[Random.Shared.Next(candidates.Count)];
    }

    private static async Task<bool> SaveReadingAsync(
        ApplicationDbContext db, Guid meterId, TimeSpan interval, bool spike, bool forcedSpike,
        CancellationToken cancellationToken)
    {
        var meter = await db.Meters.SingleOrDefaultAsync(
            candidate => candidate.Id == meterId && candidate.Status == MeterStatus.Active, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        if (meter is null || meter.LastReadingAtUtc >= now)
            return false;

        var consumption = CalculateConsumption(meter.Id, now, interval);
        if (spike)
            consumption *= 8;

        if (forcedSpike)
        {
            var threshold = await db.ZoneSettings.Where(settings => settings.ZoneId == meter.ZoneId)
                .Select(settings => (decimal?)settings.HighConsumptionThreshold)
                .SingleOrDefaultAsync(cancellationToken);
            consumption = Math.Max(consumption, (threshold ?? 0) + 0.001m);
        }

        var reading = new MeterReading
        {
            MeterId = meter.Id,
            ReadingTimestampUtc = now,
            Consumption = consumption,
            ReadingValue = meter.LastReading + consumption,
            Source = MeterReading.LiveSimulationSource
        };

        db.AddMeterReading(meter, reading);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static decimal CalculateConsumption(Guid meterId, DateTimeOffset timestamp, TimeSpan interval)
    {
        var hour = TimeZoneInfo.ConvertTime(timestamp, MeterTimeZone).TimeOfDay.TotalHours;
        var morning = Math.Exp(-Math.Pow((hour - 8) / 2.0, 2));
        var evening = Math.Exp(-Math.Pow((hour - 19) / 2.5, 2));
        var loadKw = 0.35 + 1.4 * morning + 2.0 * evening;
        var meterScale = 0.65 + meterId.ToByteArray()[0] / 255.0;
        var jitter = 0.9 + 0.2 * Random.Shared.NextDouble();
        var intervalKwh = (decimal)(loadKw * meterScale * jitter * interval.TotalHours);
        return Math.Max(0.001m, Math.Round(intervalKwh, 3, MidpointRounding.AwayFromZero));
    }
}
