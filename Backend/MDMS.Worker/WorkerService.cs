using System.Text.Json;
using MDMS.Application.Common.Interfaces;
using MDMS.Infrastructure.Messaging;
using MDMS.Worker.Commands;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace MDMS.Worker;

public sealed class WorkerService(
    IServiceScopeFactory scopeFactory,
    IOptions<RabbitMqOptions> options,
    ILogger<WorkerService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Worker started");
        var settings = options.Value;
        if (!settings.Enabled)
            return;

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await ConsumeAsync(settings, stoppingToken);
                }
                catch (Exception exception)
                {
                    if (stoppingToken.IsCancellationRequested)
                        return;

                    logger.LogWarning(exception, "The meter command consumer disconnected. Retrying in five seconds.");
                }

                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task ConsumeAsync(RabbitMqOptions settings, CancellationToken stoppingToken)
    {
        var factory = MeterCommandMessaging.CreateConnectionFactory(settings);
        factory.AutomaticRecoveryEnabled = false;
        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
        using var sessionCancellation = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        var sessionToken = sessionCancellation.Token;
        var sessionEnded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        await MeterCommandMessaging.DeclareTopologyAsync(channel, settings, stoppingToken);
        await channel.BasicQosAsync(0, prefetchCount: 1, global: false, cancellationToken: stoppingToken);
        var consumer = new AsyncEventingBasicConsumer(channel);
        channel.ChannelShutdownAsync += (_, _) =>
        {
            sessionEnded.TrySetResult();
            return Task.CompletedTask;
        };
        consumer.UnregisteredAsync += (_, _) =>
        {
            sessionEnded.TrySetResult();
            return Task.CompletedTask;
        };
        consumer.ReceivedAsync += async (_, delivery) =>
        {
            try
            {
                await HandleDeliveryAsync(channel, delivery, sessionToken);
            }
            catch (OperationCanceledException) when (sessionToken.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                // Closing the channel returns the unacknowledged delivery to the broker.
                sessionEnded.TrySetException(exception);
            }
        };

        try
        {
            await channel.BasicConsumeAsync(settings.Queue, autoAck: false, consumer, stoppingToken);
            logger.LogInformation("Consuming meter commands from {Queue}.", settings.Queue);
            await sessionEnded.Task.WaitAsync(stoppingToken);
        }
        finally
        {
            await sessionCancellation.CancelAsync();
        }
    }

    private async Task HandleDeliveryAsync(
        IChannel channel, BasicDeliverEventArgs delivery, CancellationToken cancellationToken)
    {
        MeterCommandMessage? message;
        try
        {
            message = MeterCommandMessaging.Deserialize(delivery.Body.Span);
        }
        catch (JsonException)
        {
            message = null;
        }

        var accepted = false;
        if (message is not null)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var processor = scope.ServiceProvider.GetRequiredService<MeterCommandProcessor>();
            accepted = await processor.ProcessAsync(message, cancellationToken);
        }

        if (accepted)
        {
            await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, cancellationToken);
        }
        else
        {
            logger.LogWarning("Rejecting an invalid or unmatched meter command delivery.");
            await channel.BasicRejectAsync(delivery.DeliveryTag, requeue: false, cancellationToken);
        }
    }
}
