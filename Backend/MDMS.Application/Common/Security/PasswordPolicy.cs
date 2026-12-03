using MDMS.Domain.Common;

namespace MDMS.Application.Common.Security;

public static class PasswordPolicy
{
    public static void EnsureValid(string password)
    {
        if (string.IsNullOrEmpty(password) || password.Length < 8)
        {
            throw new DomainValidationException("Password must be at least 8 characters long.");
        }

        if (!password.Any(char.IsUpper))
        {
            throw new DomainValidationException("Password must include at least one uppercase letter.");
        }

        if (!password.Any(char.IsLower))
        {
            throw new DomainValidationException("Password must include at least one lowercase letter.");
        }

        if (!password.Any(char.IsDigit))
        {
            throw new DomainValidationException("Password must include at least one number.");
        }

        if (!password.Any(c => !char.IsLetterOrDigit(c)))
        {
            throw new DomainValidationException("Password must include at least one special character.");
        }
    }
}
