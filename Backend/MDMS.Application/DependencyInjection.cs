using Microsoft.Extensions.DependencyInjection;

namespace MDMS.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Register application-layer services and handlers here.
        return services;
    }
}
