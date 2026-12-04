namespace MDMS.Infrastructure.Security;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";
    public const int DefaultExpiryMinutes = 60;

    public string SecretKey { get; set; } = string.Empty;
    public string Issuer { get; set; } = "MDMS.API";
    public string Audience { get; set; } = "MDMS.Client";
    public int ExpiryMinutes { get; set; } = DefaultExpiryMinutes;
}
