namespace MDMS.API.Security;

public sealed class SecurityOptions
{
    public const string SectionName = "Security";

    public bool RequireAuthForReads { get; set; } = true;
}
