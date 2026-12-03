using System.Text.RegularExpressions;

namespace MDMS.Application.Common.Security;

public static class UserInputValidator
{
    private static readonly Regex EmailPattern = new(@"^[^\s@]+@[^\s@]+\.[^\s@]+$", RegexOptions.Compiled);

    public static string NormalizeEmail(string? email) =>
        email?.Trim().ToLowerInvariant() ?? string.Empty;

    public static bool IsValidEmail(string normalizedEmail) =>
        !string.IsNullOrWhiteSpace(normalizedEmail) &&
        normalizedEmail.Length <= 200 &&
        EmailPattern.IsMatch(normalizedEmail);
}
