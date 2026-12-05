namespace MDMS.Web.Models.Api;

public sealed record CustomerApiDto(
    Guid Id,
    string Code,
    string Name,
    string Email,
    string? Phone,
    string Status,
    Guid? ZoneId,
    string? ZoneName,
    int MeterCount,
    DateTimeOffset CreatedAtUtc);

public sealed record CustomerDetailsApiDto(
    Guid Id,
    string Code,
    string Name,
    string Email,
    string? Phone,
    string Status,
    Guid? ZoneId,
    string? ZoneName,
    DateTimeOffset CreatedAtUtc,
    IReadOnlyList<MeterApiDto> Meters);

public sealed record CustomerQueryRequest(
    Guid? ZoneId = null,
    int Page = 1,
    int PageSize = 10,
    string? Search = null,
    string? Status = null,
    string? SortBy = null,
    string SortDirection = "asc");

public sealed record CreateCustomerApiRequest(string Name, string Email, string? Phone);

public sealed record UpdateCustomerApiRequest(string Name, string Email, string? Phone);

public sealed record SetCustomerStatusApiRequest(string Status);
