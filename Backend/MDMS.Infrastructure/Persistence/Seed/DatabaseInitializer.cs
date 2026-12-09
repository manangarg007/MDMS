using Microsoft.EntityFrameworkCore;
using MDMS.Domain.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MDMS.Infrastructure.Persistence.Seed;

public static class DatabaseInitializer
{
    public static async Task InitializeDatabaseAsync(
        this IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var logger = scope.ServiceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger(typeof(DatabaseInitializer).FullName ?? nameof(DatabaseInitializer));

        var tariff = scope.ServiceProvider.GetRequiredService<BillingTariffOptions>();
        await InitializeAsync(context, logger, tariff, cancellationToken);
    }

    public static async Task InitializeAsync(
        ApplicationDbContext context,
        ILogger logger,
        BillingTariffOptions tariff,
        CancellationToken cancellationToken = default)
    {
        await context.Database.MigrateAsync(cancellationToken);
        await MdmsSeedData.SeedAsync(context, logger, tariff, cancellationToken);
    }
}
