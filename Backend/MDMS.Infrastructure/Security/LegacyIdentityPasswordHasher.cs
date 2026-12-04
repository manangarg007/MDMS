using MDMS.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace MDMS.Infrastructure.Security;

public sealed class LegacyIdentityPasswordHasher(IOptions<PasswordHasherOptions>? options = null)
    : PasswordHasher<User>(options)
{
    public override PasswordVerificationResult VerifyHashedPassword(
        User user, string hashedPassword, string providedPassword)
    {
        if (hashedPassword.StartsWith("pbkdf2-sha256$", StringComparison.Ordinal))
        {
            return Pbkdf2PasswordHasher.VerifyPassword(providedPassword, hashedPassword)
                ? PasswordVerificationResult.SuccessRehashNeeded
                : PasswordVerificationResult.Failed;
        }

        try
        {
            return base.VerifyHashedPassword(user, hashedPassword, providedPassword);
        }
        catch (FormatException)
        {
            return PasswordVerificationResult.Failed;
        }
    }
}
