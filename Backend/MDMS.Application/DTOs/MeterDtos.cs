using MDMS.Domain.Enums;

namespace MDMS.Application.DTOs;

public sealed record MeterDto(
    Guid Id,
    string Code,
    string MeterNumber,
    Guid OwnerId,
    string OwnerName,
    Guid ZoneId,
    string ZoneName,
    string Address,
    MeterStatus Status,
    decimal LastReading,
    DateTimeOffset? LastReadingAtUtc,
    DateOnly InstalledDate,
    TariffCategory TariffCategory,
    Guid ConcurrencyToken = default);

public sealed record MeterReadingDto(
    Guid Id,
    Guid MeterId,
    decimal ReadingValue,
    decimal Consumption,
    DateTimeOffset ReadingTimestampUtc,
    string Source,
    string? Notes);

public sealed record MeterDetailsDto(
    Guid Id,
    string Code,
    string MeterNumber,
    Guid OwnerId,
    string OwnerName,
    string? OwnerEmail,
    Guid ZoneId,
    string ZoneName,
    string Address,
    MeterStatus Status,
    decimal LastReading,
    DateTimeOffset? LastReadingAtUtc,
    DateOnly InstalledDate,
    TariffCategory TariffCategory,
    IReadOnlyList<MeterReadingDto> RecentReadings,
    Guid ConcurrencyToken = default);

public sealed record MeterQueryParams(
    Guid? ZoneId = null,
    Guid? OwnerId = null,
    int Page = 1,
    int PageSize = 10,
    string? Search = null,
    MeterStatus? Status = null,
    TariffCategory? TariffCategory = null,
    string? SortBy = null,
    string SortDirection = "asc");

public sealed record MeterReadingQueryParams(
    DateTimeOffset? FromUtc = null,
    DateTimeOffset? ToUtc = null,
    int Page = 1,
    int PageSize = 50);

public sealed record CreateMeterRequest(
    string MeterNumber,
    Guid OwnerId,
    Guid? ZoneId,
    string Address,
    DateOnly InstalledDate,
    TariffCategory TariffCategory = TariffCategory.Residential,
    decimal LastReading = 0m,
    MeterStatus Status = MeterStatus.Active);

public sealed record UpdateMeterRequest(
    string MeterNumber,
    Guid OwnerId,
    Guid? ZoneId,
    string Address,
    DateOnly InstalledDate,
    TariffCategory TariffCategory,
    decimal LastReading,
    Guid? ConcurrencyToken = null);

public sealed record SetMeterStatusRequest(MeterStatus Status, Guid? ConcurrencyToken = null);

public sealed record BulkDeactivateMetersRequest(IReadOnlyList<Guid> MeterIds);

public sealed record BulkOperationResultDto(int UpdatedCount, IReadOnlyList<Guid> UpdatedIds, int SkippedCount = 0)
{
    public int DeactivatedCount => UpdatedCount;
}

public sealed record BatchImportMetersRequest(IReadOnlyList<CreateMeterRequest> Items);

public sealed record BatchImportResultDto<T>(int ImportedCount, IReadOnlyList<T> Items);
