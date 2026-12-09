using System.Text.Json;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.DTOs;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;
using MDMS.Worker.Commands;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace MDMS.Tests.UseCases.BulkCommands;

public sealed class MeterCommandProcessorTests
{
    [Theory]
    [InlineData(MeterStatus.Active, MeterCommandStatus.Succeeded, 1)]
    [InlineData(MeterStatus.Maintenance, MeterCommandStatus.Failed, 2)]
    public async Task Process_PersistsAttemptsAndFinalState_AndIgnoresRedelivery(
        MeterStatus meterStatus, MeterCommandStatus expectedStatus, int expectedAttempts)
    {
        var request = new BulkCommandRequest { TotalCount = 1, Status = MeterCommandStatus.Queued };
        var meter = new Meter { Status = meterStatus };
        var command = new MeterCommand
        {
            BulkCommandRequest = request,
            BulkCommandRequestId = request.Id,
            Meter = meter,
            MeterId = meter.Id,
            CommandType = MeterCommandType.PingMeter,
            Status = MeterCommandStatus.Queued
        };
        var store = new InMemoryCommandStore(command);
        var options = Options.Create(new MeterCommandExecutionOptions { MaxAttempts = 2 });
        var alerts = new RecordingAlertService();
        var processor = new MeterCommandProcessor(store, new MeterCommandSimulator(options), alerts, options,
            NullLogger<MeterCommandProcessor>.Instance);
        var message = new MeterCommandMessage(command.Id, request.Id, meter.Id, command.CommandType, DateTimeOffset.UtcNow);

        Assert.True(await processor.ProcessAsync(message, CancellationToken.None));
        Assert.True(await processor.ProcessAsync(message, CancellationToken.None));
        Assert.Empty(alerts.Evaluations);
        Assert.Empty(store.Readings);

        Assert.Equal(expectedAttempts + 1, store.Saves.Count);
        Assert.All(store.Saves.Take(expectedAttempts), snapshot =>
        {
            Assert.Equal(MeterCommandStatus.Processing, snapshot.CommandStatus);
            Assert.Equal(MeterCommandStatus.Processing, snapshot.BatchStatus);
            Assert.Null(snapshot.CompletedAtUtc);
        });
        Assert.Equal(Enumerable.Range(1, expectedAttempts), store.Saves.Take(expectedAttempts).Select(s => s.Attempts));
        var completed = store.Saves[^1];
        Assert.Equal(expectedStatus, completed.CommandStatus);
        Assert.Equal(expectedStatus, completed.BatchStatus);
        Assert.Equal(expectedAttempts, completed.Attempts);
        Assert.NotNull(completed.CompletedAtUtc);

        if (expectedStatus == MeterCommandStatus.Succeeded)
        {
            Assert.Equal((1, 0), (completed.SucceededCount, completed.FailedCount));
            Assert.Null(completed.Error);
            using var result = JsonDocument.Parse(Assert.IsType<string>(completed.Payload));
            Assert.True(result.RootElement.GetProperty("online").GetBoolean());
            Assert.True(result.RootElement.GetProperty("simulated").GetBoolean());
        }
        else
        {
            Assert.Equal((0, 1), (completed.SucceededCount, completed.FailedCount));
            Assert.Null(completed.Payload);
            Assert.Equal("The meter is unavailable.", completed.Error);
        }
    }

    [Fact]
    public async Task LatestReading_PersistsConsumptionAndEvaluatesItOnceAcrossRedelivery()
    {
        var request = new BulkCommandRequest { TotalCount = 1, Status = MeterCommandStatus.Queued };
        var meter = new Meter { Status = MeterStatus.Active, LastReading = 1200m };
        var command = new MeterCommand
        {
            BulkCommandRequest = request,
            BulkCommandRequestId = request.Id,
            Meter = meter,
            MeterId = meter.Id,
            CommandType = MeterCommandType.RequestLatestReading,
            Status = MeterCommandStatus.Queued
        };
        var store = new InMemoryCommandStore(command);
        var options = Options.Create(new MeterCommandExecutionOptions { SimulatedConsumptionKwh = 651m });
        var alerts = new RecordingAlertService();
        var processor = new MeterCommandProcessor(store, new MeterCommandSimulator(options), alerts, options,
            NullLogger<MeterCommandProcessor>.Instance);
        var message = new MeterCommandMessage(command.Id, request.Id, meter.Id, command.CommandType, DateTimeOffset.UtcNow);

        Assert.True(await processor.ProcessAsync(message, CancellationToken.None));
        Assert.True(await processor.ProcessAsync(message, CancellationToken.None));

        var reading = Assert.Single(store.Readings);
        Assert.Equal(meter.Id, reading.MeterId);
        Assert.Equal(1851m, reading.ReadingValue);
        Assert.Equal(reading.ReadingValue, meter.LastReading);
        Assert.Equal(reading.ReadingTimestampUtc, meter.LastReadingAtUtc);
        Assert.Equal((meter.Id, 651m), Assert.Single(alerts.Evaluations));
        Assert.Equal(reading.Consumption, Assert.Single(alerts.Evaluations).Consumption);
        Assert.Equal(MeterCommandStatus.Succeeded, store.Saves[^1].CommandStatus);
    }

    private sealed class RecordingAlertService : IAlertService
    {
        public List<(Guid MeterId, decimal Consumption)> Evaluations { get; } = [];

        public Task<Alert?> CreateHighConsumptionAlertAsync(Guid meterId, decimal consumption, CancellationToken cancellationToken)
        {
            Evaluations.Add((meterId, consumption));
            return Task.FromResult<Alert?>(null);
        }

        public Task<AlertDto> SetAlertStatusAsync(Guid id, SetAlertStatusRequest request, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class InMemoryCommandStore(MeterCommand command) : IMeterCommandStore
    {
        public List<Snapshot> Saves { get; } = [];
        public List<MeterReading> Readings { get; } = [];

        public Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken) =>
            action(cancellationToken);

        public void AddReading(Meter meter, MeterReading reading)
        {
            Readings.Add(reading);
            meter.LastReading = reading.ReadingValue;
            meter.LastReadingAtUtc = reading.ReadingTimestampUtc;
        }

        public Task<bool> ExecuteLockedAsync(
            MeterCommandMessage message, Func<CancellationToken, Task<bool>> action, CancellationToken cancellationToken) =>
            action(cancellationToken);

        public Task<MeterCommand?> FindAsync(Guid commandId, CancellationToken cancellationToken) =>
            Task.FromResult(command.Id == commandId ? command : null);

        public Task<Dictionary<MeterCommandStatus, int>> CountOtherCommandsAsync(
            Guid requestId, Guid commandId, CancellationToken cancellationToken) =>
            Task.FromResult(new Dictionary<MeterCommandStatus, int>());

        public Task SaveChangesAsync(CancellationToken cancellationToken)
        {
            var batch = command.BulkCommandRequest;
            Saves.Add(new Snapshot(command.Status, batch.Status, command.AttemptCount, command.CompletedAtUtc,
                command.ResultPayload, command.ErrorMessage, batch.SucceededCount, batch.FailedCount));
            return Task.CompletedTask;
        }
    }

    private sealed record Snapshot(
        MeterCommandStatus CommandStatus, MeterCommandStatus BatchStatus, int Attempts, DateTimeOffset? CompletedAtUtc,
        string? Payload, string? Error, int SucceededCount, int FailedCount);
}
