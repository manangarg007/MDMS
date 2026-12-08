using System.Text.Json;
using System.Text.Json.Serialization;
using MDMS.Application.Common.Interfaces;
using RabbitMQ.Client;

namespace MDMS.Infrastructure.Messaging;

public static class MeterCommandMessaging
{
    internal static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public static MeterCommandMessage? Deserialize(ReadOnlySpan<byte> body) =>
        JsonSerializer.Deserialize<MeterCommandMessage>(body, SerializerOptions);

    public static ConnectionFactory CreateConnectionFactory(RabbitMqOptions options) => new()
    {
        HostName = options.HostName,
        Port = options.Port,
        UserName = options.UserName,
        Password = options.Password,
        VirtualHost = options.VirtualHost
    };

    public static async Task DeclareTopologyAsync(
        IChannel channel, RabbitMqOptions options, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(options.Exchange))
        {
            await channel.ExchangeDeclareAsync(
                options.Exchange, ExchangeType.Direct, durable: true, autoDelete: false,
                cancellationToken: cancellationToken);
        }

        if (string.IsNullOrWhiteSpace(options.Queue))
            return;

        await channel.QueueDeclareAsync(
            options.Queue, durable: true, exclusive: false, autoDelete: false,
            cancellationToken: cancellationToken);

        if (!string.IsNullOrWhiteSpace(options.Exchange))
        {
            await channel.QueueBindAsync(
                options.Queue, options.Exchange, options.RoutingKey, cancellationToken: cancellationToken);
        }
    }
}
