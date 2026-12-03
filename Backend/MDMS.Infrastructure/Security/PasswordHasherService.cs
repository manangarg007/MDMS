using MDMS.Application.Common.Interfaces;

namespace MDMS.Infrastructure.Security;

public sealed class PasswordHasherService : IPasswordHasher
{
    private readonly Pbkdf2PasswordHasher _hasher = new();

    public string HashPassword(string password) => _hasher.HashPassword(password);

    public bool VerifyPassword(string password, string encodedHash) => _hasher.VerifyPassword(password, encodedHash);
}