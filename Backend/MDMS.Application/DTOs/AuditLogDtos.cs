using MDMS.Domain.Enums;

namespace MDMS.Application.DTOs;

public sealed record AuditLogDto(
    Guid Id,
    string Code,
    DateTimeOffset TimestampUtc,
    Guid? UserId,
    string UserName,
    string Action,
    string Resource,
    string? ResourceId,
    AuditLogStatus Status,
    string? Details);

public sealed record AuditLogQueryParams(
    Guid? UserId = null,
    AuditLogStatus? Status = null,
    DateTimeOffset? FromUtc = null,
    DateTimeOffset? ToUtc = null,
    int Page = 1,
    int PageSize = 15,
    string? Search = null,
    string? SortBy = null,
    string SortDirection = "desc",
    string? Resource = null);
