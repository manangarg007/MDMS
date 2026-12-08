using MDMS.Infrastructure;
using MDMS.Worker;
using MDMS.Worker.Commands;

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory
});

builder.Services.AddPersistence(builder.Configuration);
builder.Services.AddMessaging(builder.Configuration);
builder.Services.AddOptions<MeterCommandExecutionOptions>()
    .BindConfiguration(MeterCommandExecutionOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddSingleton<MeterCommandSimulator>();
builder.Services.AddScoped<IMeterCommandStore, MeterCommandStore>();
builder.Services.AddScoped<MeterCommandProcessor>();
builder.Services.AddHostedService<WorkerService>();

using var host = builder.Build();
await host.RunAsync();
