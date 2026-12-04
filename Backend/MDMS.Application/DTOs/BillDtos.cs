using MDMS.Domain.Enums;

namespace MDMS.Application.DTOs;

public sealed record BillDto(
    Guid Id,
    string Code,
    Guid UserId,
    string UserName,
    Guid MeterId,
    string MeterNumber,
    string BillingMonth,
    decimal Units,
    decimal Amount,
    DateOnly GeneratedDate,
    DateOnly DueDate,
    DateOnly? PaidDate,
    BillStatus Status);

public sealed record BillDayDto(
    Guid Id,
    Guid BillId,
    DateOnly Date,
    decimal Reading,
    decimal Consumption,
    decimal Cost);

public sealed record BillDetailsDto(
    Guid Id,
    string Code,
    Guid UserId,
    string UserName,
    Guid MeterId,
    string MeterNumber,
    string BillingMonth,
    decimal Units,
    decimal Amount,
    DateOnly GeneratedDate,
    DateOnly DueDate,
    DateOnly? PaidDate,
    BillStatus Status,
    IReadOnlyList<BillDayDto> DailyBreakdowns);

public sealed record BillQueryParams(
    Guid? UserId = null,
    Guid? MeterId = null,
    BillStatus? Status = null,
    string? BillingMonth = null,
    int Page = 1,
    int PageSize = 12,
    string? SortBy = null,
    string SortDirection = "desc",
    Guid? ZoneId = null,
    string? Search = null,
    DateOnly? FromDate = null,
    DateOnly? ToDate = null);
