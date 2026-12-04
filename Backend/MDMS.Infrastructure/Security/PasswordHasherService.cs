using MDMS.Application.Common.Interfaces;
using MDMS.Domain.Entities;
using Microsoft.AspNetCore.Identity;

namespace MDMS.Infrastructure.Security;

public sealed class PasswordHasherService(
    IPasswordHasher<User> hasher,
    IdentityUserStore? store = null) : IPasswordHasher
{
    public PasswordHasherService() : this(new LegacyIdentityPasswordHasher()) { }

    public string HashPassword(string password) => hasher.HashPassword(new User(), password);

    public bool VerifyPassword(string password, string encodedHash) =>
        hasher.VerifyHashedPassword(new User(), encodedHash, password) != PasswordVerificationResult.Failed;

    public async Task<bool> VerifyLoginAsync(User user, string password, CancellationToken cancellationToken)
    {
        var originalHash = user.PasswordHash;
        var result = hasher.VerifyHashedPassword(user, originalHash, password);
        if (result != PasswordVerificationResult.SuccessRehashNeeded)
            return result == PasswordVerificationResult.Success;

        var upgradedHash = hasher.HashPassword(user, password);
        if (store is not null && !await store.TryUpgradePasswordAsync(user.Id, originalHash, upgradedHash, cancellationToken))
        {
            var current = await store.FindByIdAsync(user.Id.ToString(), cancellationToken);
            return current is not null && current.Status == user.Status
                && VerifyPassword(password, current.PasswordHash);
        }

        user.PasswordHash = upgradedHash;
        return true;
    }
}
