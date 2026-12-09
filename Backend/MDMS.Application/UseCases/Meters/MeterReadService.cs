using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;

namespace MDMS.Application.UseCases.Meters;

public sealed class MeterReadService : IMeterReadService
{
    private const int RecentReadingsPreviewLimit = 30;

    private static readonly HashSet<string> AllowedSortFields = new(StringComparer.OrdinalIgnoreCase)
    {
        "code",
        "meternumber",
        "ownername",
        "zonename",
        "status",
        "lastreading",
        "installeddate",
        "tariffcategory"
    };

    private readonly IApplicationDbContext _db;
    private readonly IAsyncQueryableExecutor _executor;

    public MeterReadService(IApplicationDbContext db, IAsyncQueryableExecutor executor)
    {
        _db = db;
        _executor = executor;
    }

    public static bool IsAllowedSortField(string? sortBy) =>
        string.IsNullOrWhiteSpace(sortBy) || AllowedSortFields.Contains(sortBy.Trim());

    public async Task<PagedResult<MeterDto>> GetMetersAsync(
        MeterQueryParams query,
        CancellationToken cancellationToken = default)
    {
        var (page, pageSize) = PaginationBounds.Clamp(query.Page, query.PageSize);
        var meters = BuildMeterListQuery(query);
        var totalCount = await _executor.CountAsync(meters, cancellationToken);
        var items = await _executor.ToListAsync(
            meters.Skip((page - 1) * pageSize).Take(pageSize),
            cancellationToken);
        return new PagedResult<MeterDto>(items, totalCount, page, pageSize);
    }

    public async Task<IReadOnlyList<MeterDto>> GetMetersForExportAsync(
        MeterQueryParams query,
        CancellationToken cancellationToken = default) =>
        await _executor.ToListAsync(BuildMeterListQuery(query), cancellationToken);

    private IQueryable<MeterDto> BuildMeterListQuery(MeterQueryParams query)
    {
        var baseQuery = _db.Meters;

        if (query.ZoneId.HasValue)
        {
            baseQuery = baseQuery.Where(m => m.ZoneId == query.ZoneId.Value);
        }

        if (query.OwnerId.HasValue)
        {
            baseQuery = baseQuery.Where(m => m.OwnerId == query.OwnerId.Value);
        }

        if (query.Status.HasValue)
        {
            baseQuery = baseQuery.Where(m => m.Status == query.Status.Value);
        }

        if (query.TariffCategory.HasValue)
        {
            baseQuery = baseQuery.Where(m => m.TariffCategory == query.TariffCategory.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            baseQuery = baseQuery.Where(m =>
                m.Code.ToLower().Contains(term) ||
                m.MeterNumber.ToLower().Contains(term) ||
                m.Owner.Name.ToLower().Contains(term) ||
                m.Zone.Name.ToLower().Contains(term) ||
                m.Address.ToLower().Contains(term));
        }

        var desc = PaginationBounds.IsDescending(query.SortDirection);
        var sortKey = query.SortBy?.Trim().ToLowerInvariant() ?? "code";

        var sorted = sortKey switch
        {
            "meternumber" => desc ? baseQuery.OrderByDescending(m => m.MeterNumber) : baseQuery.OrderBy(m => m.MeterNumber),
            "ownername" => desc ? baseQuery.OrderByDescending(m => m.Owner.Name) : baseQuery.OrderBy(m => m.Owner.Name),
            "zonename" => desc ? baseQuery.OrderByDescending(m => m.Zone.Name) : baseQuery.OrderBy(m => m.Zone.Name),
            "status" => desc ? baseQuery.OrderByDescending(m => m.Status) : baseQuery.OrderBy(m => m.Status),
            "lastreading" => desc ? baseQuery.OrderByDescending(m => m.LastReading) : baseQuery.OrderBy(m => m.LastReading),
            "installeddate" => desc ? baseQuery.OrderByDescending(m => m.InstalledDate) : baseQuery.OrderBy(m => m.InstalledDate),
            "tariffcategory" => desc ? baseQuery.OrderByDescending(m => m.TariffCategory) : baseQuery.OrderBy(m => m.TariffCategory),
            _ => desc ? baseQuery.OrderByDescending(m => m.Code) : baseQuery.OrderBy(m => m.Code)
        };

        return sorted.Select(m => new MeterDto(
            m.Id,
            m.Code,
            m.MeterNumber,
            m.OwnerId,
            m.Owner.Name,
            m.ZoneId,
            m.Zone.Name,
            m.Address,
            m.Status,
            m.LastReading,
            m.LastReadingAtUtc,
            m.InstalledDate,
            m.TariffCategory,
            m.ConcurrencyToken));
    }

    public async Task<MeterDetailsDto?> GetMeterByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var meter = await _executor.FirstOrDefaultAsync(
            _db.Meters
                .Where(m => m.Id == id)
                .Select(m => new
                {
                    m.Id,
                    m.Code,
                    m.MeterNumber,
                    m.OwnerId,
                    OwnerName = m.Owner.Name,
                    OwnerEmail = m.Owner.Email,
                    m.ZoneId,
                    ZoneName = m.Zone.Name,
                    m.Address,
                    m.Status,
                    m.LastReading,
                    m.LastReadingAtUtc,
                    m.InstalledDate,
                    m.TariffCategory,
                    m.ConcurrencyToken
                }),
            cancellationToken);

        if (meter is null)
        {
            return null;
        }

        var recentReadings = await _executor.ToListAsync(
            _db.MeterReadings
                .Where(r => r.MeterId == id)
                .OrderByDescending(r => r.ReadingTimestampUtc)
                .Take(RecentReadingsPreviewLimit)
                .Select(r => new MeterReadingDto(
                    r.Id,
                    r.MeterId,
                    r.ReadingValue,
                    r.Consumption,
                    r.ReadingTimestampUtc,
                    r.Source,
                    r.Notes)),
            cancellationToken);

        return new MeterDetailsDto(
            meter.Id,
            meter.Code,
            meter.MeterNumber,
            meter.OwnerId,
            meter.OwnerName,
            meter.OwnerEmail,
            meter.ZoneId,
            meter.ZoneName,
            meter.Address,
            meter.Status,
            meter.LastReading,
            meter.LastReadingAtUtc,
            meter.InstalledDate,
            meter.TariffCategory,
            recentReadings,
            meter.ConcurrencyToken);
    }

    public async Task<PagedResult<MeterReadingDto>> GetMeterReadingsAsync(
        Guid meterId,
        MeterReadingQueryParams query,
        CancellationToken cancellationToken = default)
    {
        var (page, pageSize) = PaginationBounds.Clamp(query.Page, query.PageSize);

        var readingsQuery = _db.MeterReadings.Where(r => r.MeterId == meterId);

        if (query.FromUtc.HasValue)
        {
            readingsQuery = readingsQuery.Where(r => r.ReadingTimestampUtc >= query.FromUtc.Value);
        }

        if (query.ToUtc.HasValue)
        {
            readingsQuery = readingsQuery.Where(r => r.ReadingTimestampUtc <= query.ToUtc.Value);
        }

        var totalCount = await _executor.CountAsync(readingsQuery, cancellationToken);
        var offset = (long)(page - 1) * pageSize;
        if (offset >= totalCount)
            return new PagedResult<MeterReadingDto>([], totalCount, page, pageSize);

        var projected = readingsQuery.OrderByDescending(r => r.ReadingTimestampUtc).ThenBy(r => r.Id)
            .Skip((int)offset)
            .Take(pageSize)
            .Select(r => new MeterReadingDto(
                r.Id,
                r.MeterId,
                r.ReadingValue,
                r.Consumption,
                r.ReadingTimestampUtc,
                r.Source,
                r.Notes));

        var items = await _executor.ToListAsync(projected, cancellationToken);
        return new PagedResult<MeterReadingDto>(items, totalCount, page, pageSize);
    }

    public Task<bool> MeterExistsAsync(
        Guid id,
        CancellationToken cancellationToken = default) =>
        _executor.AnyAsync(_db.Meters.Where(m => m.Id == id), cancellationToken);
}
