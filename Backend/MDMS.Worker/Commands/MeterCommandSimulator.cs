using System.Text.Json;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;

namespace MDMS.Worker.Commands;

public sealed class MeterCommandSimulator
{
    public async Task<(string? Payload, string? Error)> ExecuteAsync(
        MeterCommandType commandType, Meter meter, CancellationToken cancellationToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);

        if (meter.Status != MeterStatus.Active)
            return (null, "The meter is unavailable.");

        var now = DateTimeOffset.UtcNow;
        return commandType switch
        {
            MeterCommandType.PingMeter => (JsonSerializer.Serialize(new
            {
                online = true,
                latencyMs = Random.Shared.Next(25, 81),
                respondedAtUtc = now,
                simulated = true
            }), null),
            MeterCommandType.RequestLatestReading => (JsonSerializer.Serialize(new
            {
                readingValue = meter.LastReading + 0.1m,
                unit = "kWh",
                readingAtUtc = now,
                simulated = true
            }), null),
            _ => (null, "The command type is unsupported.")
        };
    }
}
