using System.Text.Json;
using MDMS.Application.Common.Interfaces;
using MDMS.Domain.Enums;
using MDMS.Infrastructure;
using MDMS.Infrastructure.Messaging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace MDMS.Tests.Infrastructure;

public sealed class RabbitMqOptionsAndPublisherTests
{
    [Fact]
    public void AddInfrastructure_BindsRabbitMqOptionsFromConfiguration()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=mdms_test;Username=postgres;Password=postgres",
                ["RabbitMQ:Enabled"] = "true",
                ["RabbitMQ:HostName"] = "rabbitmq.internal",
                ["RabbitMQ:Port"] = "5673",
                ["RabbitMQ:UserName"] = "mdms_user",
                ["RabbitMQ:Password"] = "secret",
                ["RabbitMQ:VirtualHost"] = "/mdms",
                ["RabbitMQ:Exchange"] = "mdms.commands.ex",
                ["RabbitMQ:Queue"] = "mdms.commands.q",
                ["RabbitMQ:RoutingKey"] = "commands.dispatch"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(configuration);

        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<RabbitMqOptions>>().Value;
        var publisher = provider.GetRequiredService<IMeterCommandPublisher>();

        Assert.True(options.Enabled);
        Assert.Equal("rabbitmq.internal", options.HostName);
        Assert.Equal(5673, options.Port);
        Assert.Equal("mdms_user", options.UserName);
        Assert.Equal("secret", options.Password);
        Assert.Equal("/mdms", options.VirtualHost);
        Assert.Equal("mdms.commands.ex", options.Exchange);
        Assert.Equal("mdms.commands.q", options.Queue);
        Assert.Equal("commands.dispatch", options.RoutingKey);
        Assert.IsType<RabbitMqMeterCommandPublisher>(publisher);
    }

    [Fact]
    public async Task PublishAsync_WhenDisabled_CompletesWithoutConnecting()
    {
        var options = Options.Create(new RabbitMqOptions
        {
            Enabled = false,
            HostName = "nonexistent.invalid"
        });

        await using var publisher = new RabbitMqMeterCommandPublisher(
            options,
            NullLogger<RabbitMqMeterCommandPublisher>.Instance);

        var message = new MeterCommandMessage(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            MeterCommandType.PingMeter,
            DateTimeOffset.UtcNow);

        var published = await publisher.PublishAsync(message);
        Assert.False(published);
    }

    [Fact]
    public void SerializeMessage_UsesCamelCaseAndStringEnum()
    {
        var commandId = Guid.NewGuid();
        var bulkId = Guid.NewGuid();
        var meterId = Guid.NewGuid();
        var queuedAt = new DateTimeOffset(2026, 12, 8, 9, 0, 0, TimeSpan.Zero);

        var bytes = RabbitMqMeterCommandPublisher.SerializeMessage(
            new MeterCommandMessage(
                commandId,
                bulkId,
                meterId,
                MeterCommandType.RequestLatestReading,
                queuedAt));

        using var doc = JsonDocument.Parse(bytes);
        Assert.Equal(commandId.ToString(), doc.RootElement.GetProperty("commandId").GetString());
        Assert.Equal(bulkId.ToString(), doc.RootElement.GetProperty("bulkCommandRequestId").GetString());
        Assert.Equal(meterId.ToString(), doc.RootElement.GetProperty("meterId").GetString());
        Assert.Equal("RequestLatestReading", doc.RootElement.GetProperty("commandType").GetString());
        Assert.Equal(
            new MeterCommandMessage(commandId, bulkId, meterId, MeterCommandType.RequestLatestReading, queuedAt),
            MeterCommandMessaging.Deserialize(bytes));
    }
}
