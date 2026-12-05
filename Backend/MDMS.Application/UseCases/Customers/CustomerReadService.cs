using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;

namespace MDMS.Application.UseCases.Customers;

public sealed class CustomerReadService : ICustomerReadService
{
    private static readonly HashSet<string> AllowedSortFields = new(StringComparer.OrdinalIgnoreCase)
    {
        "code",
        "name",
        "email",
        "status",
        "metercount",
        "createdat"
    };

    private readonly IApplicationDbContext _db;
    private readonly IAsyncQueryableExecutor _executor;

    public CustomerReadService(IApplicationDbContext db, IAsyncQueryableExecutor executor)
    {
        _db = db;
        _executor = executor;
    }

    public static bool IsAllowedSortField(string? sortBy) =>
        string.IsNullOrWhiteSpace(sortBy) || AllowedSortFields.Contains(sortBy.Trim());

    public async Task<PagedResult<UserDto>> GetUsersAsync(
        CustomerQueryParams query,
        CancellationToken cancellationToken = default)
    {
        var (page, pageSize) = PaginationBounds.Clamp(query.Page, query.PageSize);
        var filtered = ApplyFilters(_db.Users, query, enforceEndUserRole: false);
        var sorted = ApplySorting(filtered, query.SortBy, query.SortDirection);

        var totalCount = await _executor.CountAsync(sorted, cancellationToken);
        var projected = sorted
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(u => new UserDto(
                u.Id,
                u.Code,
                u.Name,
                u.Email,
                u.Phone,
                u.Role,
                u.Status,
                u.ZoneId,
                u.Zone != null ? u.Zone.Name : null,
                u.Meters.Count,
                u.CreatedAtUtc,
                u.DeactivatedAtUtc,
                u.ConcurrencyToken));

        var items = await _executor.ToListAsync(projected, cancellationToken);
        return new PagedResult<UserDto>(items, totalCount, page, pageSize);
    }

    public async Task<PagedResult<CustomerDto>> GetCustomersAsync(
        CustomerQueryParams query,
        CancellationToken cancellationToken = default)
    {
        var (page, pageSize) = PaginationBounds.Clamp(query.Page, query.PageSize);
        var filtered = ApplyFilters(_db.Users, query, enforceEndUserRole: true);
        var sorted = ApplySorting(filtered, query.SortBy, query.SortDirection);

        var totalCount = await _executor.CountAsync(sorted, cancellationToken);
        var projected = sorted
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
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
                u.ConcurrencyToken));

        var items = await _executor.ToListAsync(projected, cancellationToken);
        return new PagedResult<CustomerDto>(items, totalCount, page, pageSize);
    }

    public async Task<CustomerDetailsDto?> GetCustomerByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var customer = await _executor.FirstOrDefaultAsync(
            _db.Users
                .Where(u => u.Id == id && u.Role == UserRole.EndUser)
                .Select(u => new
                {
                    u.Id,
                    u.Code,
                    u.Name,
                    u.Email,
                    u.Phone,
                    u.Status,
                    u.ZoneId,
                    ZoneName = u.Zone != null ? u.Zone.Name : null,
                    u.CreatedAtUtc,
                    u.ConcurrencyToken
                }),
            cancellationToken);

        if (customer is null)
        {
            return null;
        }

        var meters = await _executor.ToListAsync(
            _db.Meters
                .Where(m => m.OwnerId == id)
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

        return new CustomerDetailsDto(
            customer.Id,
            customer.Code,
            customer.Name,
            customer.Email,
            customer.Phone,
            customer.Status,
            customer.ZoneId,
            customer.ZoneName,
            customer.CreatedAtUtc,
            meters,
            customer.ConcurrencyToken);
    }

    private static IQueryable<User> ApplyFilters(
        IQueryable<User> query,
        CustomerQueryParams filter,
        bool enforceEndUserRole)
    {
        if (enforceEndUserRole)
        {
            query = query.Where(u => u.Role == UserRole.EndUser);
        }
        else if (filter.Role.HasValue)
        {
            query = query.Where(u => u.Role == filter.Role.Value);
        }

        if (filter.ZoneId.HasValue)
        {
            query = query.Where(u => u.ZoneId == filter.ZoneId.Value);
        }

        if (filter.Status.HasValue)
        {
            query = query.Where(u => u.Status == filter.Status.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim().ToLowerInvariant();
            query = query.Where(u =>
                u.Code.ToLower().Contains(term) ||
                u.Name.ToLower().Contains(term) ||
                u.Email.ToLower().Contains(term) ||
                (u.Phone != null && u.Phone.ToLower().Contains(term)));
        }

        return query;
    }

    private static IQueryable<User> ApplySorting(
        IQueryable<User> query,
        string? sortBy,
        string sortDirection)
    {
        var desc = PaginationBounds.IsDescending(sortDirection);
        var key = sortBy?.Trim().ToLowerInvariant() ?? "code";

        return key switch
        {
            "name" => desc ? query.OrderByDescending(u => u.Name) : query.OrderBy(u => u.Name),
            "email" => desc ? query.OrderByDescending(u => u.Email) : query.OrderBy(u => u.Email),
            "status" => desc ? query.OrderByDescending(u => u.Status) : query.OrderBy(u => u.Status),
            "metercount" => desc
                ? query.OrderByDescending(u => u.Meters.Count)
                : query.OrderBy(u => u.Meters.Count),
            "createdat" => desc ? query.OrderByDescending(u => u.CreatedAtUtc) : query.OrderBy(u => u.CreatedAtUtc),
            _ => desc ? query.OrderByDescending(u => u.Code) : query.OrderBy(u => u.Code)
        };
    }
}
