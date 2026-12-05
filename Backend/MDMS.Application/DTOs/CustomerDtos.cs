using MDMS.Domain.Enums;

namespace MDMS.Application.DTOs;

public sealed record UserDto(
    Guid Id,
    string Code,
    string Name,
    string Email,
    string? Phone,
    UserRole Role,
    UserStatus Status,
    Guid? ZoneId,
    string? ZoneName,
    int MeterCount,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? DeactivatedAtUtc,
    Guid ConcurrencyToken = default);

public sealed record CustomerDto(
    Guid Id,
    string Code,
    string Name,
    string Email,
    string? Phone,
    UserStatus Status,
    Guid? ZoneId,
    string? ZoneName,
    int MeterCount,
    DateTimeOffset CreatedAtUtc,
    Guid ConcurrencyToken = default);

public sealed record CustomerDetailsDto(
    Guid Id,
    string Code,
    string Name,
    string Email,
    string? Phone,
    UserStatus Status,
    Guid? ZoneId,
    string? ZoneName,
    DateTimeOffset CreatedAtUtc,
    IReadOnlyList<MeterDto> Meters,
    Guid ConcurrencyToken = default);

public sealed record CustomerQueryParams(
    Guid? ZoneId = null,
    int Page = 1,
    int PageSize = 10,
    string? Search = null,
    UserStatus? Status = null,
    UserRole? Role = null,
    string? SortBy = null,
    string SortDirection = "asc");

public sealed record CreateCustomerRequest(string Name, string Email, string? Phone);

public sealed record UpdateCustomerRequest(
    string Name,
    string Email,
    string? Phone,
    Guid? ConcurrencyToken = null);

public sealed record SetCustomerStatusRequest(UserStatus Status, Guid? ConcurrencyToken = null);

public sealed record BatchImportCustomersRequest(IReadOnlyList<CreateCustomerRequest> Items);

public sealed record UpdateUserRequest(
    string Name,
    string Email,
    string? Phone,
    Guid? ZoneId,
    Guid? ConcurrencyToken = null);

public sealed record SetUserStatusRequest(UserStatus Status, Guid? ConcurrencyToken = null);

public sealed record CreateUserRequest(
    string Name,
    string Email,
    string? Phone,
    UserRole Role,
    Guid? ZoneId);
