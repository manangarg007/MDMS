using MDMS.Infrastructure;
using MDMS.Worker;

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory
});

builder.Services.AddPersistence(builder.Configuration);
builder.Services.AddMessaging(builder.Configuration);
builder.Services.AddHostedService<WorkerService>();

using var host = builder.Build();
await host.RunAsync();
