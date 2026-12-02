namespace MDMS.Web.Models.Api;

/// <summary>Frontend DTO matching the list fields returned by GET /api/zones.</summary>
public sealed record ZoneDto
{
    public Guid Id { get; init; }
    public string Code { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Location { get; init; } = string.Empty;
    public string Pincode { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public double? Latitude { get; init; }
    public double? Longitude { get; init; }
    public Guid? AdminId { get; init; }
    public string? AdminName { get; init; }
    public int TotalMeters { get; init; }
    public int CustomerCount { get; init; }
    public string Status { get; init; } = string.Empty;
}
