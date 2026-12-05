namespace MDMS.Web.Models.Api;

public sealed record MeterApiDto(
    Guid Id,
    string Code,
    string MeterNumber,
    Guid OwnerId,
    string OwnerName,
    Guid ZoneId,
    string ZoneName,
    string Address,
    string Status,
    decimal LastReading,
    DateTimeOffset? LastReadingAtUtc,
    DateOnly InstalledDate,
    string TariffCategory,
    Guid ConcurrencyToken = default);

public sealed record MeterReadingApiDto(
    Guid Id,
    Guid MeterId,
    decimal ReadingValue,
    decimal Consumption,
    DateTimeOffset ReadingTimestampUtc,
    string Source,
    string? Notes);

public sealed record MeterDetailsApiDto(
    Guid Id,
    string Code,
    string MeterNumber,
    Guid OwnerId,
    string OwnerName,
    string? OwnerEmail,
    Guid ZoneId,
    string ZoneName,
    string Address,
    string Status,
    decimal LastReading,
    DateTimeOffset? LastReadingAtUtc,
    DateOnly InstalledDate,
    string TariffCategory,
    IReadOnlyList<MeterReadingApiDto> RecentReadings,
    Guid ConcurrencyToken = default);

public sealed record MeterQueryRequest(
    Guid? ZoneId = null,
    Guid? OwnerId = null,
    int Page = 1,
    int PageSize = 10,
    string? Search = null,
    string? Status = null,
    string? TariffCategory = null,
    string? SortBy = null,
    string SortDirection = "asc");

public sealed record MeterReadingQueryRequest(
    DateTimeOffset? FromUtc = null,
    DateTimeOffset? ToUtc = null,
    int Page = 1,
    int PageSize = 50);

public sealed record CreateMeterApiRequest(
    string MeterNumber,
    Guid OwnerId,
    Guid? ZoneId,
    string Address,
    DateOnly InstalledDate,
    string TariffCategory,
    decimal LastReading,
    string Status);

public sealed record UpdateMeterApiRequest(
    string MeterNumber,
    Guid OwnerId,
    Guid? ZoneId,
    string Address,
    DateOnly InstalledDate,
    string TariffCategory,
    decimal LastReading,
    Guid? ConcurrencyToken = null);

public sealed record SetMeterStatusApiRequest(string Status,
    Guid? ConcurrencyToken = null);
