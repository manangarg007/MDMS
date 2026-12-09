using System.Text.Json;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using MDMS.Domain.Configuration;
using MDMS.Domain.Enums;

namespace MDMS.Application.UseCases.Bills;

public sealed class BillReadService : IBillReadService
{
    private static readonly HashSet<string> AllowedSortFields = new(StringComparer.OrdinalIgnoreCase)
    {
        "code", "billingmonth", "units", "amount", "generateddate", "duedate", "status", "username"
    };

    private readonly IApplicationDbContext _db;
    private readonly IAsyncQueryableExecutor _executor;
    private readonly BillingTariffOptions _tariffOptions;

    public BillReadService(
        IApplicationDbContext db,
        IAsyncQueryableExecutor executor,
        BillingTariffOptions? tariffOptions = null)
    {
        _db = db;
        _executor = executor;
        _tariffOptions = tariffOptions ?? new BillingTariffOptions();
    }

    public static bool IsAllowedSortField(string? sortBy) =>
        string.IsNullOrWhiteSpace(sortBy) || AllowedSortFields.Contains(sortBy.Trim());

    public async Task<PagedResult<BillDto>> GetBillsAsync(
        BillQueryParams query,
        CancellationToken cancellationToken = default)
    {
        var (page, pageSize) = PaginationBounds.Clamp(query.Page, query.PageSize);
        var bills = _db.Bills;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        if (query.UserId.HasValue) bills = bills.Where(b => b.UserId == query.UserId.Value);
        if (query.MeterId.HasValue) bills = bills.Where(b => b.MeterId == query.MeterId.Value);
        if (query.ZoneId.HasValue) bills = bills.Where(b => b.Meter.ZoneId == query.ZoneId.Value);
        if (query.Status == BillStatus.Overdue)
        {
            bills = bills.Where(b => b.Status == BillStatus.Overdue ||
                                     (b.Status != BillStatus.Paid && b.DueDate < today));
        }
        else if (query.Status == BillStatus.Pending)
        {
            bills = bills.Where(b => (b.Status == BillStatus.Pending || b.Status == BillStatus.Unpaid) &&
                                     b.DueDate >= today);
        }
        else if (query.Status.HasValue)
        {
            bills = bills.Where(b => b.Status == query.Status.Value);
        }
        if (!string.IsNullOrWhiteSpace(query.BillingMonth))
        {
            var month = query.BillingMonth.Trim();
            bills = bills.Where(b => b.BillingMonth == month);
        }
        if (query.FromDate.HasValue) bills = bills.Where(b => b.GeneratedDate >= query.FromDate.Value);
        if (query.ToDate.HasValue) bills = bills.Where(b => b.GeneratedDate <= query.ToDate.Value);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            Guid? billId = Guid.TryParse(term, out var id) ? id : null;
            bills = bills.Where(b => b.Id == billId ||
                                     b.Code.ToLower().Contains(term) ||
                                     b.User.Name.ToLower().Contains(term) ||
                                     b.Meter.MeterNumber.ToLower().Contains(term));
        }

        var desc = PaginationBounds.IsDescending(query.SortDirection);
        var sort = query.SortBy?.Trim().ToLowerInvariant() ?? "billingmonth";
        var sorted = sort switch
        {
            "code" => desc ? bills.OrderByDescending(b => b.Code) : bills.OrderBy(b => b.Code),
            "units" => desc ? bills.OrderByDescending(b => b.Units) : bills.OrderBy(b => b.Units),
            "amount" => desc ? bills.OrderByDescending(b => b.Amount) : bills.OrderBy(b => b.Amount),
            "generateddate" => desc ? bills.OrderByDescending(b => b.GeneratedDate) : bills.OrderBy(b => b.GeneratedDate),
            "duedate" => desc ? bills.OrderByDescending(b => b.DueDate) : bills.OrderBy(b => b.DueDate),
            "status" => desc ? bills.OrderByDescending(b => b.Status) : bills.OrderBy(b => b.Status),
            "username" => desc ? bills.OrderByDescending(b => b.User.Name) : bills.OrderBy(b => b.User.Name),
            _ => desc ? bills.OrderByDescending(b => b.BillingMonth) : bills.OrderBy(b => b.BillingMonth)
        };

        var total = await _executor.CountAsync(sorted, cancellationToken);
        var items = await _executor.ToListAsync(sorted
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(b => new BillDto(
                b.Id, b.Code, b.UserId, b.User.Name, b.MeterId, b.Meter.MeterNumber,
                b.BillingMonth, b.Units, b.Amount, b.GeneratedDate, b.DueDate, b.PaidDate,
                b.Status == BillStatus.Paid
                    ? BillStatus.Paid
                    : b.Status == BillStatus.Overdue || b.DueDate < today
                        ? BillStatus.Overdue
                        : BillStatus.Pending,
                b.OpeningReading, b.ClosingReading, 0m,
                b.Status != BillStatus.Paid && b.DueDate < today
                    ? _tariffOptions.LateFee
                    : 0m)),
            cancellationToken);

        return new PagedResult<BillDto>(items, total, page, pageSize);
    }

    public async Task<BillDetailsDto?> GetBillByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var bill = await _executor.FirstOrDefaultAsync(_db.Bills
            .Where(b => b.Id == id)
            .Select(b => new
            {
                b.Id, b.Code, b.UserId, UserName = b.User.Name, b.MeterId,
                MeterNumber = b.Meter.MeterNumber, b.BillingMonth, b.Units, b.Amount,
                b.GeneratedDate, b.DueDate, b.PaidDate,
                Status = b.Status == BillStatus.Paid
                    ? BillStatus.Paid
                    : b.Status == BillStatus.Overdue || b.DueDate < today
                        ? BillStatus.Overdue
                        : BillStatus.Pending,
                b.OpeningReading, b.ClosingReading, b.TariffBreakdownJson
            }), cancellationToken);

        if (bill is null) return null;

        var days = await _executor.ToListAsync(_db.BillDays
            .Where(d => d.BillId == id)
            .OrderBy(d => d.Date)
            .Select(d => new BillDayDto(d.Id, d.BillId, d.Date, d.Reading, d.Consumption, d.Cost)),
            cancellationToken);

        var breakdown = bill.TariffBreakdownJson is null
            ? new ProgressiveTariff(_tariffOptions).Calculate(0m) with { IsReference = true }
            : JsonSerializer.Deserialize<BillTariffBreakdownDto>(bill.TariffBreakdownJson);

        return new BillDetailsDto(
            bill.Id, bill.Code, bill.UserId, bill.UserName, bill.MeterId, bill.MeterNumber,
            bill.BillingMonth, bill.Units, bill.Amount, bill.GeneratedDate, bill.DueDate,
            bill.PaidDate, bill.Status, days,
            bill.OpeningReading, bill.ClosingReading, TariffBreakdown: breakdown,
            LateFeeIfPaidToday: _tariffOptions.GetLateFee(bill.Status, bill.DueDate, DateOnly.FromDateTime(DateTime.UtcNow)));
    }

    public Task<TariffDto> GetActiveTariffAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(new TariffDto(
            Guid.Empty,
            "CONFIG",
            "Progressive slab tariff",
            0m,
            _tariffOptions.Currency,
            true,
            DateTimeOffset.UtcNow));
}
