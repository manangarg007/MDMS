using System.Globalization;
using MDMS.Application.Common.Interfaces;
using MDMS.Domain.Configuration;
using MDMS.Domain.Entities;
using MDMS.Infrastructure.Email;
using MDMS.Infrastructure.Payments;
using MDMS.Infrastructure.Messaging;
using MDMS.Infrastructure.Persistence;
using MDMS.Infrastructure.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace MDMS.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddPersistence(configuration);
        services.AddMessaging(configuration);
        services.AddScoped<IUserPreferenceStore, UserPreferenceStore>();

        var jwtSection = configuration.GetSection(JwtOptions.SectionName);
        var jwtOptions = new JwtOptions
        {
            SecretKey = jwtSection[nameof(JwtOptions.SecretKey)] ?? string.Empty,
            Issuer = jwtSection[nameof(JwtOptions.Issuer)] ?? "MDMS.API",
            Audience = jwtSection[nameof(JwtOptions.Audience)] ?? "MDMS.Client",
            ExpiryMinutes = int.TryParse(jwtSection[nameof(JwtOptions.ExpiryMinutes)], out var exp) ? exp : JwtOptions.DefaultExpiryMinutes
        };
        services.AddSingleton(Options.Create(jwtOptions));

        var emailSection = configuration.GetSection(EmailOptions.SectionName);
        var emailOptions = new EmailOptions
        {
            Mode = emailSection[nameof(EmailOptions.Mode)] ?? "Mailbox",
            FromAddress = emailSection[nameof(EmailOptions.FromAddress)] ?? "noreply@mdms.in",
            FromName = emailSection[nameof(EmailOptions.FromName)] ?? "MDMS Notifications",
            AppBaseUrl = emailSection[nameof(EmailOptions.AppBaseUrl)] ?? "http://localhost:5173",
            RazorAppBaseUrl = emailSection[nameof(EmailOptions.RazorAppBaseUrl)] ?? string.Empty,
            SmtpHost = emailSection[nameof(EmailOptions.SmtpHost)] ?? string.Empty,
            SmtpPort = int.TryParse(emailSection[nameof(EmailOptions.SmtpPort)], out var port) ? port : 587,
            SmtpUsername = emailSection[nameof(EmailOptions.SmtpUsername)] ?? string.Empty,
            SmtpPassword = emailSection[nameof(EmailOptions.SmtpPassword)] ?? string.Empty,
            EnableSsl = !bool.TryParse(emailSection[nameof(EmailOptions.EnableSsl)], out var ssl) || ssl
        };
        services.AddSingleton(Options.Create(emailOptions));

        var billingSection = configuration.GetSection(BillingTariffOptions.SectionName);
        var billingOptions = new BillingTariffOptions
        {
            FixedRatePerKwh = decimal.TryParse(
                    billingSection[nameof(BillingTariffOptions.FixedRatePerKwh)],
                    NumberStyles.Number,
                    CultureInfo.InvariantCulture,
                    out var rate) && rate > 0m
                ? rate
                : BillingTariffOptions.DefaultFixedRatePerKwh,
            DueDays = int.TryParse(
                    billingSection[nameof(BillingTariffOptions.DueDays)],
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out var dueDays) && dueDays > 0
                ? dueDays
                : BillingTariffOptions.DefaultDueDays,
            Currency = string.IsNullOrWhiteSpace(billingSection[nameof(BillingTariffOptions.Currency)])
                ? "INR"
                : billingSection[nameof(BillingTariffOptions.Currency)]!.Trim()
        };
        services.AddSingleton(billingOptions);
        services.AddSingleton(Options.Create(billingOptions));

        services.AddDataProtection();
        services.AddIdentityCore<User>()
            .AddRoles<MdmsIdentityRole>()
            .AddUserStore<IdentityUserStore>()
            .AddRoleStore<IdentityRoleStore>()
            .AddTokenProvider<AccountSetupTokenProvider>(AccountSetupService.Provider);
        services.AddScoped<IdentityUserStore>(sp =>
            (IdentityUserStore)sp.GetRequiredService<IUserStore<User>>());
        services.AddScoped<IPasswordHasher<User>, LegacyIdentityPasswordHasher>();
        services.AddScoped<IPasswordHasher, PasswordHasherService>();
        services.AddSingleton<IJwtTokenGenerator, JwtTokenGenerator>();
        services.AddScoped<IEmailService, EmailService>();
        services.AddScoped<IAccountSetupService, AccountSetupService>();

        var razorpaySection = configuration.GetSection(RazorpayOptions.SectionName);
        var razorpayOptions = new RazorpayOptions
        {
            KeyId = razorpaySection[nameof(RazorpayOptions.KeyId)] ?? string.Empty,
            KeySecret = razorpaySection[nameof(RazorpayOptions.KeySecret)] ?? string.Empty,
            Currency = string.IsNullOrWhiteSpace(razorpaySection[nameof(RazorpayOptions.Currency)])
                ? "INR"
                : razorpaySection[nameof(RazorpayOptions.Currency)]!.Trim().ToUpperInvariant()
        };
        services.AddSingleton(razorpayOptions);
        services.AddHttpClient<IRazorpayGateway, RazorpayGateway>(client =>
            client.BaseAddress = new Uri("https://api.razorpay.com/v1/"));

        return services;
    }

    public static IServiceCollection AddPersistence(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("DefaultConnection is not configured.");
        }

        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.FullName)));

        services.AddScoped<IApplicationDbContext>(sp =>
            sp.GetRequiredService<ApplicationDbContext>());
        services.AddScoped<IPasswordResetTokenRedemption>(sp =>
            sp.GetRequiredService<ApplicationDbContext>());
        services.AddScoped<IOpenAlertStore>(sp =>
            sp.GetRequiredService<ApplicationDbContext>());
        services.AddScoped<IAsyncQueryableExecutor, EfAsyncQueryableExecutor>();

        return services;
    }

    public static IServiceCollection AddMessaging(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var rabbitSection = configuration.GetSection(RabbitMqOptions.SectionName);
        var rabbitOptions = new RabbitMqOptions
        {
            Enabled = !bool.TryParse(rabbitSection[nameof(RabbitMqOptions.Enabled)], out var rabbitEnabled) || rabbitEnabled,
            HostName = FirstNonEmpty(rabbitSection[nameof(RabbitMqOptions.HostName)], rabbitSection["Host"], "localhost"),
            Port = int.TryParse(rabbitSection[nameof(RabbitMqOptions.Port)], out var rabbitPort) && rabbitPort > 0 ? rabbitPort : 5672,
            UserName = FirstNonEmpty(rabbitSection[nameof(RabbitMqOptions.UserName)], rabbitSection["Username"], "guest"),
            Password = FirstNonEmpty(rabbitSection[nameof(RabbitMqOptions.Password)], null, "guest"),
            VirtualHost = FirstNonEmpty(rabbitSection[nameof(RabbitMqOptions.VirtualHost)], null, "/"),
            Exchange = FirstNonEmpty(rabbitSection[nameof(RabbitMqOptions.Exchange)], null, "mdms.meter.commands"),
            Queue = FirstNonEmpty(rabbitSection[nameof(RabbitMqOptions.Queue)], null, "mdms.meter.commands.queue"),
            RoutingKey = FirstNonEmpty(rabbitSection[nameof(RabbitMqOptions.RoutingKey)], null, "meter.command")
        };
        services.AddSingleton(Options.Create(rabbitOptions));
        services.AddSingleton<IMeterCommandPublisher, RabbitMqMeterCommandPublisher>();

        return services;
    }

    private static string FirstNonEmpty(string? primary, string? secondary, string fallback) =>
        !string.IsNullOrWhiteSpace(primary) ? primary.Trim()
        : !string.IsNullOrWhiteSpace(secondary) ? secondary.Trim()
        : fallback;
}
