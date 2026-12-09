using MDMS.Domain.Enums;

namespace MDMS.Application.DTOs;

public sealed record CreateBulkCommandRequest(
    MeterCommandType CommandType,
    IReadOnlyList<Guid> MeterIds);

public sealed record BulkCommandRequestSummaryDto(
    Guid Id,
    MeterCommandType CommandType,
    MeterCommandStatus Status,
    Guid RequestedByUserId,
    string RequestedByUserName,
    Guid? ZoneId,
    string? ZoneName,
    int TotalCount,
    int SucceededCount,
    int FailedCount,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    string? ErrorMessage);

public sealed record MeterCommandDto(
    Guid Id,
    Guid BulkCommandRequestId,
    Guid MeterId,
    string MeterCode,
    string MeterNumber,
    Guid ZoneId,
    string ZoneName,
    MeterCommandType CommandType,
    MeterCommandStatus Status,
    int AttemptCount,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? QueuedAtUtc,
    DateTimeOffset? StartedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    string? ResultPayload,
    string? ErrorMessage);

public sealed record BulkCommandRequestQueryParams(
    int Page = 1,
    int PageSize = 10,
    MeterCommandType? CommandType = null,
    MeterCommandStatus? Status = null,
    Guid? ZoneId = null,
    string? SortBy = null,
    string SortDirection = "desc",
    bool CompletedOnly = false);

public sealed record MeterCommandQueryParams(
    int Page = 1,
    int PageSize = 10,
    MeterCommandStatus? Status = null,
    string? Search = null,
    string? SortBy = null,
    string SortDirection = "asc");
