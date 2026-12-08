namespace MDMS.Worker;

public sealed class WorkerService(ILogger<WorkerService> logger) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Worker started");
        return Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
    }
}
