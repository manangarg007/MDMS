using Microsoft.Extensions.Logging;

namespace MDMS.Infrastructure.Persistence.Seed;

public static class DatabaseInitializer
{
    public static Task InitializeAsync(ApplicationDbContext context, ILogger logger, CancellationToken cancellationToken = default)
    {
        // Hook for future EF Core migration/seed execution.
        logger.LogDebug("DatabaseInitializer invoked (no seeders configured yet).");
        return Task.CompletedTask;
    }
}
