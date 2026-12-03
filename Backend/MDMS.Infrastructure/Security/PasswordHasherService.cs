using MDMS.Application.Common.Interfaces;

namespace MDMS.Infrastructure.Security;

public sealed class PasswordHasherService : IPasswordHasher
{
    public string HashPassword(string password) =>
        Pbkdf2PasswordHasher.HashPassword(password);

    public bool VerifyPassword(string password, string encodedHash) =>
        Pbkdf2PasswordHasher.VerifyPassword(password, encodedHash);
}
