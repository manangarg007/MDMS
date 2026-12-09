using MDMS.Infrastructure;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.UseCases.Alerts;
using MDMS.Worker;
using MDMS.Worker.Commands;

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory
});

builder.Services.AddPersistence(builder.Configuration);
builder.Services.AddMessaging(builder.Configuration);
builder.Services.AddSingleton<ICurrentUser, WorkerCurrentUser>();
builder.Services.AddScoped<IAlertService, AlertService>();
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
