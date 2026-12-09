using MDMS.Application.Common.Interfaces;
using MDMS.Application.UseCases.Alerts;
using MDMS.Application.UseCases.AuditLogs;
using MDMS.Application.UseCases.Auth;
using MDMS.Application.UseCases.Bills;
using MDMS.Application.UseCases.BulkCommands;
using MDMS.Application.UseCases.Customers;
using MDMS.Application.UseCases.Dashboards;
using MDMS.Application.UseCases.Meters;
using MDMS.Application.UseCases.Notifications;
using MDMS.Application.UseCases.Payments;
using MDMS.Application.UseCases.Reports;
using MDMS.Application.UseCases.Settings;
using MDMS.Application.UseCases.Zones;
using Microsoft.Extensions.DependencyInjection;

namespace MDMS.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IZoneReadService, ZoneReadService>();
        services.AddScoped<IZoneMarkerReadService, ZoneMarkerReadService>();
        services.AddScoped<IZoneService, ZoneService>();
        services.AddScoped<ICustomerReadService, CustomerReadService>();
        services.AddScoped<ICustomerService, CustomerService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IMeterReadService, MeterReadService>();
        services.AddScoped<IMeterService, MeterService>();
        services.AddScoped<IBillReadService, BillReadService>();
        services.AddScoped<IBillService, BillService>();
        services.AddScoped<IPaymentService, PaymentService>();
        services.AddScoped<IAlertReadService, AlertReadService>();
        services.AddScoped<IAlertService, AlertService>();
        services.AddScoped<INotificationReadService, NotificationReadService>();
        services.AddScoped<INotificationInboxService, NotificationService>();
        services.AddScoped<IAuditLogReadService, AuditLogReadService>();
        services.AddScoped<IAuditLogService, AuditLogService>();
        services.AddScoped<ISettingsReadService, SettingsReadService>();
        services.AddScoped<ISettingsService, SettingsService>();
        services.AddScoped<IDashboardReadService, DashboardReadService>();
        services.AddScoped<IConsumptionReportService, ConsumptionReportService>();
        services.AddScoped<IBulkCommandService, BulkCommandService>();
        services.AddScoped<IBulkCommandReadService, BulkCommandReadService>();

        return services;
    }
}
