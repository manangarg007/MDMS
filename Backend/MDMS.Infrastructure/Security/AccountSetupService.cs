using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Security;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;
using MDMS.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MDMS.Infrastructure.Security;

internal sealed class AccountSetupTokenOptions : DataProtectionTokenProviderOptions
{
    public AccountSetupTokenOptions()
    {
        Name = "MDMS.AccountSetup.v1";
        TokenLifespan = TimeSpan.FromHours(24);
    }
}

internal sealed class AccountSetupTokenProvider(
    IDataProtectionProvider dataProtection,
    IOptions<AccountSetupTokenOptions> options,
    ILogger<DataProtectorTokenProvider<User>> logger)
    : DataProtectorTokenProvider<User>(dataProtection, options, logger);

internal sealed class AccountSetupService(
    ApplicationDbContext database,
    UserManager<User> userManager,
    IEmailService email) : IAccountSetupService
{
    public const string Provider = "AccountSetup";

    public async Task SendSetupLinkAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await PendingAccounts().SingleOrDefaultAsync(x => x.Id == userId, cancellationToken);
        if (user is null)
            return;

        var identityToken = await userManager.GenerateUserTokenAsync(user, Provider, Purpose(user.Email));
        var token = $"{user.Id:N}.{WebEncoders.Base64UrlEncode(Convert.FromBase64String(identityToken))}";
        await email.SendAccountSetupEmailAsync(user.Email, user.Name, token, cancellationToken);
    }

    public async Task<bool> CompleteAsync(
        string token, string newPassword, CancellationToken cancellationToken = default)
    {
        PasswordPolicy.EnsureValid(newPassword);
        if (string.IsNullOrWhiteSpace(token) || token.Length is < 34 or > 2048 ||
            token[32] != '.' || !Guid.TryParseExact(token[..32], "N", out var userId))
            return false;

        string identityToken;
        try
        {
            identityToken = Convert.ToBase64String(WebEncoders.Base64UrlDecode(token[33..]));
        }
        catch (FormatException)
        {
            return false;
        }

        var user = await PendingAccounts().SingleOrDefaultAsync(x => x.Id == userId, cancellationToken);
        if (user is null || !await userManager.VerifyUserTokenAsync(user, Provider, Purpose(user.Email), identityToken))
            return false;

        var hash = userManager.PasswordHasher.HashPassword(user, newPassword);
        var now = DateTimeOffset.UtcNow;
        // The database checks eligibility and consumes the setup state in the same update.
        var updated = await PendingAccounts()
            .Where(x => x.Id == userId && x.Email == user.Email)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.PasswordHash, hash)
                .SetProperty(x => x.UpdatedAtUtc, now), cancellationToken);
        return updated == 1;
    }

    private IQueryable<User> PendingAccounts() => database.Users.AsNoTracking().Where(user =>
        user.Status == UserStatus.Active && user.PasswordHash == string.Empty &&
        (user.Role == UserRole.ZoneAdmin || user.Role == UserRole.EndUser));

    private static string Purpose(string email) => $"AccountSetup:{email}";
}
