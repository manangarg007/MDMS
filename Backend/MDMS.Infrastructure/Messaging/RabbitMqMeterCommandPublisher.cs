using System.Text.Json;
using System.Text.Json.Serialization;
using MDMS.Application.Common.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace MDMS.Infrastructure.Messaging;

public sealed class RabbitMqMeterCommandPublisher : IMeterCommandPublisher, IAsyncDisposable, IDisposable
{
    internal static readonly JsonSerializerOptions SerializerOptions = CreateSerializerOptions();

    private readonly RabbitMqOptions _options;
    private readonly ILogger<RabbitMqMeterCommandPublisher> _logger;
    private readonly SemaphoreSlim _connectionLock = new(1, 1);
    private IConnection? _connection;
    private bool _topologyDeclared;

    public RabbitMqMeterCommandPublisher(
        IOptions<RabbitMqOptions> options,
        ILogger<RabbitMqMeterCommandPublisher> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public Task<bool> PublishAsync(
        MeterCommandMessage message,
        CancellationToken cancellationToken = default) =>
        PublishBatchAsync([message], cancellationToken);

    public async Task<bool> PublishBatchAsync(
        IReadOnlyList<MeterCommandMessage> messages,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(messages);
        if (messages.Count == 0)
        {
            return false;
        }

        if (!_options.Enabled)
        {
            _logger.LogDebug(
                "RabbitMQ publishing is disabled; skipping {Count} meter command message(s).",
                messages.Count);
            return false;
        }

        var connection = await GetOrCreateConnectionAsync(cancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);

        await EnsureTopologyAsync(channel, cancellationToken);

        foreach (var message in messages)
        {
            var body = SerializeMessage(message);
            var properties = new BasicProperties
            {
                ContentType = "application/json",
                DeliveryMode = DeliveryModes.Persistent,
                MessageId = message.CommandId.ToString("D"),
                CorrelationId = message.BulkCommandRequestId.ToString("D"),
                Timestamp = new AmqpTimestamp(message.QueuedAtUtc.ToUnixTimeSeconds())
            };

            await channel.BasicPublishAsync(
                exchange: _options.Exchange,
                routingKey: _options.RoutingKey,
                mandatory: false,
                basicProperties: properties,
                body: body,
                cancellationToken: cancellationToken);
        }

        _logger.LogInformation(
            "Published {Count} meter command message(s) to RabbitMQ exchange '{Exchange}' with routing key '{RoutingKey}'.",
            messages.Count,
            _options.Exchange,
            _options.RoutingKey);

        return true;
    }

    public static byte[] SerializeMessage(MeterCommandMessage message) =>
        JsonSerializer.SerializeToUtf8Bytes(message, SerializerOptions);

    private async Task<IConnection> GetOrCreateConnectionAsync(CancellationToken cancellationToken)
    {
        if (_connection is { IsOpen: true })
        {
            return _connection;
        }

        await _connectionLock.WaitAsync(cancellationToken);
        try
        {
            if (_connection is { IsOpen: true })
            {
                return _connection;
            }

            if (_connection is not null)
            {
                await _connection.DisposeAsync();
                _connection = null;
            }

            _topologyDeclared = false;

            var factory = new ConnectionFactory
            {
                HostName = _options.HostName,
                Port = _options.Port,
                UserName = _options.UserName,
                Password = _options.Password,
                VirtualHost = _options.VirtualHost
            };

            _connection = await factory.CreateConnectionAsync(cancellationToken);
            return _connection;
        }
        finally
        {
            _connectionLock.Release();
        }
    }

    private async Task EnsureTopologyAsync(IChannel channel, CancellationToken cancellationToken)
    {
        if (_topologyDeclared)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(_options.Exchange))
        {
            await channel.ExchangeDeclareAsync(
                exchange: _options.Exchange,
                type: ExchangeType.Direct,
                durable: true,
                autoDelete: false,
                arguments: null,
                cancellationToken: cancellationToken);
        }

        if (!string.IsNullOrWhiteSpace(_options.Queue))
        {
            await channel.QueueDeclareAsync(
                queue: _options.Queue,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: null,
                cancellationToken: cancellationToken);

            if (!string.IsNullOrWhiteSpace(_options.Exchange))
            {
                await channel.QueueBindAsync(
                    queue: _options.Queue,
                    exchange: _options.Exchange,
                    routingKey: _options.RoutingKey,
                    arguments: null,
                    cancellationToken: cancellationToken);
            }
        }

        _topologyDeclared = true;
    }

    private static JsonSerializerOptions CreateSerializerOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
            _connection = null;
        }

        _connectionLock.Dispose();
    }

    public void Dispose()
    {
        _connection?.Dispose();
        _connection = null;
        _connectionLock.Dispose();
    }
}
