namespace MDMS.Web.Models.Api;

public sealed record CreateBulkCommandApiRequest(
    string CommandType,
    IReadOnlyList<Guid> MeterIds);

public sealed record BulkCommandRequestSummaryApiDto(
    Guid Id,
    string CommandType,
    string Status,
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

public sealed record MeterCommandApiDto(
    Guid Id,
    Guid BulkCommandRequestId,
    Guid MeterId,
    string MeterCode,
    string MeterNumber,
    Guid ZoneId,
    string ZoneName,
    string CommandType,
    string Status,
    int AttemptCount,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? QueuedAtUtc,
    DateTimeOffset? StartedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    string? ResultPayload,
    string? ErrorMessage);

public sealed record MeterCommandsQueryRequest(
    int Page = 1,
    int PageSize = 10,
    string? Status = null,
    string? Search = null,
    string? SortBy = null,
    string SortDirection = "asc");
