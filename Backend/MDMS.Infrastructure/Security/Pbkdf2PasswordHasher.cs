using System.Security.Cryptography;
using System.Text;
using MDMS.Application.Common.Interfaces;

namespace MDMS.Infrastructure.Security;

public sealed class Pbkdf2PasswordHasher : IPasswordHasher
{
    public const int DefaultIterations = 120_000;
    private const int KeySizeBytes = 32;
    private const string AlgorithmPrefix = "pbkdf2-sha256";

    public string HashPassword(string password) => HashPasswordWithSalt(password);

    public static string HashPasswordWithSalt(string password, string? customSalt = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(password);

        var salt = string.IsNullOrEmpty(customSalt)
            ? Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant()
            : customSalt;

        var derived = Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(password),
            Encoding.UTF8.GetBytes(salt),
            DefaultIterations,
            HashAlgorithmName.SHA256,
            KeySizeBytes);

        var hex = Convert.ToHexString(derived).ToLowerInvariant();
        return $"{AlgorithmPrefix}${DefaultIterations}${salt}${hex}";
    }

    public bool VerifyPassword(string password, string encodedHash)
    {
        if (string.IsNullOrEmpty(password) || string.IsNullOrWhiteSpace(encodedHash))
        {
            return false;
        }

        var parts = encodedHash.Split('$');
        if (parts.Length != 4 ||
            !string.Equals(parts[0], AlgorithmPrefix, StringComparison.Ordinal) ||
            !int.TryParse(parts[1], out var iterations) ||
            iterations < 1 ||
            string.IsNullOrEmpty(parts[2]))
        {
            return false;
        }

        byte[] expectedBytes;
        try
        {
            expectedBytes = Convert.FromHexString(parts[3]);
        }
        catch (FormatException)
        {
            return false;
        }

        if (expectedBytes.Length != KeySizeBytes)
        {
            return false;
        }

        var actualBytes = Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(password),
            Encoding.UTF8.GetBytes(parts[2]),
            iterations,
            HashAlgorithmName.SHA256,
            KeySizeBytes);

        return CryptographicOperations.FixedTimeEquals(actualBytes, expectedBytes);
    }
}
