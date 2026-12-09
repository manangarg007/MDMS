using MDMS.Application.Common.Interfaces;
using MDMS.Domain.Common;
using MDMS.Domain.Entities;
using MDMS.Infrastructure;
using MDMS.Infrastructure.Email;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace MDMS.Tests.UseCases.Auth;

public sealed class AccountSetupTests
{
    [Fact]
    public async Task IdentityProvider_BindsTokenToAccountAndSetupPurpose()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
        var account = new User(Guid.NewGuid()) { Email = "customer@example.test" };
        var other = new User(Guid.NewGuid()) { Email = account.Email };
        const string purpose = "AccountSetup:customer@example.test";

        var token = await manager.GenerateUserTokenAsync(account, "AccountSetup", purpose);

        Assert.True(await manager.VerifyUserTokenAsync(account, "AccountSetup", purpose, token));
        Assert.False(await manager.VerifyUserTokenAsync(other, "AccountSetup", purpose, token));
        Assert.False(await manager.VerifyUserTokenAsync(account, "AccountSetup", "ResetPassword", token));
        Assert.False(await manager.VerifyUserTokenAsync(account, "AccountSetup", purpose, "invalid"));
    }

    [Fact]
    public async Task Setup_RejectsInvalidTokenAndPasswordWithoutDatabaseAccess()
    {
        await using var services = BuildServices();
        await using var scope = services.CreateAsyncScope();
        var setup = scope.ServiceProvider.GetRequiredService<IAccountSetupService>();

        Assert.False(await setup.CompleteAsync($"{Guid.NewGuid():N}.!", "ValidPassword@123"));
        await Assert.ThrowsAsync<DomainValidationException>(() => setup.CompleteAsync("invalid", "weak"));
    }

    [Theory]
    [InlineData("Development", 2)]
    [InlineData("Production", 0)]
    public async Task Mailbox_PersistsOnlyRedactedDevelopmentPreviews(string environmentName, int count)
    {
        var database = new AuthServiceTests.InMemoryAuthDbContext([], []);
        var email = new EmailService(database, new AuthServiceTests.InMemoryExecutor(),
            Options.Create(new EmailOptions { Mode = "Mailbox" }), NullLogger<EmailService>.Instance,
            new HostingEnvironment { EnvironmentName = environmentName });

        await email.SendAccountSetupEmailAsync("customer@example.test", "Customer", "setup-secret");
        await email.SendPasswordResetEmailAsync("customer@example.test", "Customer", "https://example.test/reset-secret");

        Assert.Equal(count, database.MailStore.Count);
        Assert.All(database.MailStore, preview =>
        {
            Assert.Equal("Sensitive content was redacted from this preview.", preview.Body);
            Assert.Null(preview.ResetUrl);
        });
    }

    [Theory]
    [InlineData("Razor", "https://razor.example.test")]
    [InlineData("React", "https://react.example.test")]
    [InlineData(null, "https://react.example.test")]
    public void BuildPasswordResetUrl_UsesRequestFrontend(string? frontend, string expectedBaseUrl)
    {
        var context = new DefaultHttpContext();
        if (frontend is not null)
        {
            context.Request.Headers["X-MDMS-Frontend"] = frontend;
        }

        var email = new EmailService(
            new AuthServiceTests.InMemoryAuthDbContext([], []),
            new AuthServiceTests.InMemoryExecutor(),
            Options.Create(new EmailOptions
            {
                AppBaseUrl = "https://react.example.test/",
                RazorAppBaseUrl = "https://razor.example.test/"
            }),
            NullLogger<EmailService>.Instance,
            new HostingEnvironment(),
            new HttpContextAccessor { HttpContext = context });

        Assert.Equal($"{expectedBaseUrl}/reset-password/test%2Ftoken", email.BuildPasswordResetUrl("test/token"));
    }

    private static ServiceProvider BuildServices()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=unused"
            }).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IHostEnvironment>(new HostingEnvironment { EnvironmentName = Environments.Development });
        services.AddInfrastructure(configuration);
        services.AddDataProtection().UseEphemeralDataProtectionProvider();
        return services.BuildServiceProvider();
    }
}

internal sealed class RecordingAccountSetup : IAccountSetupService
{
    public List<Guid> InvitedUsers { get; } = [];

    public Task SendSetupLinkAsync(Guid userId, CancellationToken cancellationToken)
    {
        InvitedUsers.Add(userId);
        return Task.CompletedTask;
    }

    public Task<bool> CompleteAsync(string token, string newPassword, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
}
