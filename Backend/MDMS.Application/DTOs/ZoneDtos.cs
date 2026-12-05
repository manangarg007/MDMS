using MDMS.Domain.Enums;

namespace MDMS.Application.DTOs;

public sealed record ZoneDto(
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
    ZoneStatus Status,
    Guid ConcurrencyToken = default);

public sealed record ZoneDetailsDto(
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
    ZoneStatus Status,
    IReadOnlyList<MeterDto> Meters,
    IReadOnlyList<CustomerDto> Customers,
    Guid ConcurrencyToken = default);

public sealed record ZoneQueryParams(
    int Page = 1,
    int PageSize = 10,
    string? Search = null,
    ZoneStatus? Status = null,
    Guid? AdminId = null,
    string? SortBy = null,
    string SortDirection = "asc");

public sealed record CreateZoneRequest(
    string Name,
    string Location,
    string Pincode,
    string? Description,
    double? Latitude,
    double? Longitude,
    Guid? AdminId,
    string? AdminName,
    string? AdminEmail,
    string? AdminPhone);

public sealed record UpdateZoneRequest(
    string Name,
    string Location,
    string Pincode,
    string? Description,
    double? Latitude,
    double? Longitude,
    Guid? AdminId,
    Guid? ConcurrencyToken = null);

public sealed record SetZoneStatusRequest(ZoneStatus Status, Guid? ConcurrencyToken = null);

public sealed record ZoneImpactDto(
    Guid ZoneId,
    string ZoneName,
    int TotalMeters,
    int ActiveMeters,
    int CustomerCount);
