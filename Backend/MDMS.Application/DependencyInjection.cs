using MDMS.Application.Common.Interfaces;
using MDMS.Application.UseCases.Customers;
using MDMS.Application.UseCases.Meters;
using MDMS.Application.UseCases.Zones;
using Microsoft.Extensions.DependencyInjection;

namespace MDMS.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IZoneReadService, ZoneReadService>();
        services.AddScoped<ICustomerReadService, CustomerReadService>();
        services.AddScoped<IMeterReadService, MeterReadService>();

        return services;
    }
}
