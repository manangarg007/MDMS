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
    BillStatus Status,
    decimal OpeningReading = 0m,
    decimal ClosingReading = 0m,
    decimal TariffRatePerKwh = 0m,
    decimal LateFeeIfPaidToday = 0m);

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
    IReadOnlyList<BillDayDto> DailyBreakdowns,
    decimal OpeningReading = 0m,
    decimal ClosingReading = 0m,
    decimal TariffRatePerKwh = 0m,
    BillTariffBreakdownDto? TariffBreakdown = null,
    decimal LateFeeIfPaidToday = 0m);

public sealed record BillTariffSlabDto(decimal FromUnits, decimal? ToUnits, decimal Units, decimal RatePerKwh, decimal Amount);

public sealed record BillTariffBreakdownDto(
    string Currency,
    IReadOnlyList<BillTariffSlabDto> Slabs,
    decimal EnergyCharge,
    decimal FixedCharge,
    decimal TaxRate,
    decimal TaxAmount,
    bool IsReference = false);

public sealed record GenerateBillRequest(
    Guid MeterId,
    string BillingMonth);

public sealed record TariffDto(
    Guid Id,
    string Code,
    string Name,
    decimal RatePerKwh,
    string Currency,
    bool IsActive,
    DateTimeOffset EffectiveFromUtc);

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
