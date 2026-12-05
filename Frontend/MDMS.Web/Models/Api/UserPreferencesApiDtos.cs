namespace MDMS.Web.Models.Api;

public sealed record UserPreferencesApiDto(string? Language, string? Theme);

public sealed record UpdateUserPreferencesApiRequest(string? Language, string? Theme = null);
