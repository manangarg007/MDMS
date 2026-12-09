using MDMS.Infrastructure;
using MDMS.Simulator;

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory
});

builder.Configuration.AddCommandLine(args, new Dictionary<string, string>
{
    ["--interval-min"] = "Simulator:IntervalMinSeconds",
    ["--interval-max"] = "Simulator:IntervalMaxSeconds",
    ["--spike-meter"] = "Simulator:SpikeMeter",
    ["--silence-meter"] = "Simulator:SilenceMeter"
});

builder.Services.AddPersistence(builder.Configuration);
builder.Services.AddOptions<SimulatorOptions>()
    .BindConfiguration("Simulator")
    .ValidateDataAnnotations()
    .Validate(options => options.IntervalMinSeconds <= options.IntervalMaxSeconds,
        "Simulator interval minimum must be at most the maximum.")
    .Validate(options => options.SpikeMeter != Guid.Empty && options.SilenceMeter != Guid.Empty &&
        (!options.SpikeMeter.HasValue || options.SpikeMeter != options.SilenceMeter),
        "Simulator meter IDs must be nonempty and must refer to different meters.")
    .ValidateOnStart();
builder.Services.AddHostedService<ReadingSimulator>();

using var host = builder.Build();
await host.RunAsync();
