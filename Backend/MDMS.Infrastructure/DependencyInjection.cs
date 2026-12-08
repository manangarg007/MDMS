using System.Globalization;
using MDMS.Application.Common.Interfaces;
using MDMS.Domain.Configuration;
using MDMS.Domain.Entities;
using MDMS.Infrastructure.Email;
using MDMS.Infrastructure.Payments;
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
        services.AddScoped<IAsyncQueryableExecutor, EfAsyncQueryableExecutor>();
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
        services.AddSingleton<IDummyPaymentGateway, DummyPaymentGateway>();

        return services;
    }
}
