using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using MDMS.Domain.Enums;

namespace MDMS.Application.UseCases.Zones;

public sealed class ZoneReadService : IZoneReadService
{
    private static readonly HashSet<string> AllowedSortFields = new(StringComparer.OrdinalIgnoreCase)
    {
        "code",
        "name",
        "location",
        "pincode",
        "status",
        "totalmeters"
    };

    private readonly IApplicationDbContext _db;
    private readonly IAsyncQueryableExecutor _executor;

    public ZoneReadService(IApplicationDbContext db, IAsyncQueryableExecutor executor)
    {
        _db = db;
        _executor = executor;
    }

    public static bool IsAllowedSortField(string? sortBy) =>
        string.IsNullOrWhiteSpace(sortBy) || AllowedSortFields.Contains(sortBy.Trim());

    public async Task<PagedResult<ZoneDto>> GetZonesAsync(
        ZoneQueryParams query,
        CancellationToken cancellationToken = default)
    {
        var (page, pageSize) = PaginationBounds.Clamp(query.Page, query.PageSize);
        var baseQuery = _db.Zones;

        if (query.Status.HasValue)
        {
            baseQuery = baseQuery.Where(z => z.Status == query.Status.Value);
        }

        if (query.AdminId.HasValue)
        {
            baseQuery = baseQuery.Where(z => z.AdminId == query.AdminId.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            baseQuery = baseQuery.Where(z =>
                z.Code.ToLower().Contains(term) ||
                z.Name.ToLower().Contains(term) ||
                z.Location.ToLower().Contains(term) ||
                z.Pincode.ToLower().Contains(term) ||
                (z.Admin != null && z.Admin.Name.ToLower().Contains(term)));
        }

        var desc = PaginationBounds.IsDescending(query.SortDirection);
        var sortKey = query.SortBy?.Trim().ToLowerInvariant() ?? "code";

        var sortedQuery = sortKey switch
        {
            "name" => desc ? baseQuery.OrderByDescending(z => z.Name) : baseQuery.OrderBy(z => z.Name),
            "location" => desc ? baseQuery.OrderByDescending(z => z.Location) : baseQuery.OrderBy(z => z.Location),
            "pincode" => desc ? baseQuery.OrderByDescending(z => z.Pincode) : baseQuery.OrderBy(z => z.Pincode),
            "status" => desc ? baseQuery.OrderByDescending(z => z.Status) : baseQuery.OrderBy(z => z.Status),
            "totalmeters" => desc
                ? baseQuery.OrderByDescending(z => z.Meters.Count)
                : baseQuery.OrderBy(z => z.Meters.Count),
            _ => desc ? baseQuery.OrderByDescending(z => z.Code) : baseQuery.OrderBy(z => z.Code)
        };

        var totalCount = await _executor.CountAsync(sortedQuery, cancellationToken);

        var projected = sortedQuery
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(z => new ZoneDto(
                z.Id,
                z.Code,
                z.Name,
                z.Location,
                z.Pincode,
                z.Description,
                z.Latitude,
                z.Longitude,
                z.AdminId,
                z.Admin != null ? z.Admin.Name : null,
                z.Meters.Count,
                z.Users.Count(u => u.Role == UserRole.EndUser),
                z.Status,
                z.ConcurrencyToken));

        var items = await _executor.ToListAsync(projected, cancellationToken);
        return new PagedResult<ZoneDto>(items, totalCount, page, pageSize);
    }

    public async Task<ZoneDetailsDto?> GetZoneByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var summary = await _executor.FirstOrDefaultAsync(
            _db.Zones
                .Where(z => z.Id == id)
                .Select(z => new
                {
                    z.Id,
                    z.Code,
                    z.Name,
                    z.Location,
                    z.Pincode,
                    z.Description,
                    z.Latitude,
                    z.Longitude,
                    z.AdminId,
                    AdminName = z.Admin != null ? z.Admin.Name : null,
                    TotalMeters = z.Meters.Count,
                    ActiveMeters = z.Meters.Count(m => m.Status == MeterStatus.Active),
                    CustomerCount = z.Users.Count(u => u.Role == UserRole.EndUser),
                    OpenAlerts = z.Alerts.Count(a => a.Status != AlertStatus.Resolved),
                    z.Status,
                    z.ConcurrencyToken
                }),
            cancellationToken);

        if (summary is null)
        {
            return null;
        }

        var meters = await _executor.ToListAsync(
            _db.Meters
                .Where(m => m.ZoneId == id)
                .OrderBy(m => m.Code)
                .Select(m => new MeterDto(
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
                    m.ConcurrencyToken)),
            cancellationToken);

        var customers = await _executor.ToListAsync(
            _db.Users
                .Where(u => u.ZoneId == id && u.Role == UserRole.EndUser)
                .OrderBy(u => u.Code)
                .Select(u => new CustomerDto(
                    u.Id,
                    u.Code,
                    u.Name,
                    u.Email,
                    u.Phone,
                    u.Status,
                    u.ZoneId,
                    u.Zone != null ? u.Zone.Name : null,
                    u.Meters.Count,
                    u.CreatedAtUtc,
                    u.ConcurrencyToken)),
            cancellationToken);

        return new ZoneDetailsDto(
            summary.Id,
            summary.Code,
            summary.Name,
            summary.Location,
            summary.Pincode,
            summary.Description,
            summary.Latitude,
            summary.Longitude,
            summary.AdminId,
            summary.AdminName,
            summary.TotalMeters,
            summary.ActiveMeters,
            summary.CustomerCount,
            summary.OpenAlerts,
            summary.Status,
            meters,
            customers,
            summary.ConcurrencyToken);
    }
}
