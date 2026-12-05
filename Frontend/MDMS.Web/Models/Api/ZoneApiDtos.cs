namespace MDMS.Web.Models.Api;

public sealed record ZoneApiDto(
    Guid Id,
    string Code,
    string Name,
    string Location,
    string Pincode,
    string Description,
    double? Latitude,
    double? Longitude,
    Guid? AdminId,
    string? AdminName,
    int TotalMeters,
    int CustomerCount,
    string Status);

public sealed record ZoneDetailsApiDto(
    Guid Id,
    string Code,
    string Name,
    string Location,
    string Pincode,
    string Description,
    double? Latitude,
    double? Longitude,
    Guid? AdminId,
    string? AdminName,
    int TotalMeters,
    int ActiveMeters,
    int CustomerCount,
    int OpenAlerts,
    string Status,
    IReadOnlyList<MeterApiDto> Meters,
    IReadOnlyList<CustomerApiDto> Customers);

public sealed record ZoneQueryRequest(
    int Page = 1,
    int PageSize = 10,
    string? Search = null,
    string? Status = null,
    Guid? AdminId = null,
    string? SortBy = null,
    string SortDirection = "asc");

public sealed record CreateZoneApiRequest(
    string Name, string Location, string Pincode, string? Description,
    double? Latitude, double? Longitude, string? AdminName, string? AdminEmail, string? AdminPhone);

public sealed record UpdateZoneApiRequest(
    string Name, string Location, string Pincode, string? Description,
    double? Latitude, double? Longitude, Guid? AdminId);

public sealed record SetZoneStatusApiRequest(string Status);

public sealed record ZoneImpactApiDto(Guid ZoneId, string ZoneName, int TotalMeters, int ActiveMeters, int CustomerCount);
