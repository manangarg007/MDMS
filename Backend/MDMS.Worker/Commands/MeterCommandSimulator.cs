using System.Text.Json;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;
using Microsoft.Extensions.Options;

namespace MDMS.Worker.Commands;

public sealed class MeterCommandSimulator(IOptions<MeterCommandExecutionOptions> options)
{
    public async Task<(string? Payload, string? Error, MeterReading? Reading)> ExecuteAsync(
        MeterCommandType commandType, Meter meter, CancellationToken cancellationToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);

        if (meter.Status != MeterStatus.Active)
            return (null, "The meter is unavailable.", null);

        var now = DateTimeOffset.UtcNow;
        return commandType switch
        {
            MeterCommandType.PingMeter => (JsonSerializer.Serialize(new
            {
                online = true,
                latencyMs = Random.Shared.Next(25, 81),
                respondedAtUtc = now,
                simulated = true
            }), null, null),
            MeterCommandType.RequestLatestReading => CreateReading(meter, now),
            _ => (null, "The command type is unsupported.", null)
        };
    }

    private (string Payload, string? Error, MeterReading Reading) CreateReading(Meter meter, DateTimeOffset now)
    {
        var consumption = Math.Round(options.Value.SimulatedConsumptionKwh, 3, MidpointRounding.AwayFromZero);
        var reading = new MeterReading
        {
            MeterId = meter.Id,
            ReadingValue = meter.LastReading + consumption,
            Consumption = consumption,
            ReadingTimestampUtc = now,
            Source = "WorkerSimulation"
        };
        return (JsonSerializer.Serialize(new
        {
            readingValue = reading.ReadingValue,
            consumption = reading.Consumption,
            unit = "kWh",
            readingAtUtc = reading.ReadingTimestampUtc,
            simulated = true
        }), null, reading);
    }
}
