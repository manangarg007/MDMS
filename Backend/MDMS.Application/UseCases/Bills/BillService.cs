using System.Globalization;
using System.Text.RegularExpressions;
using MDMS.Application.Common.Audit;
using MDMS.Application.Common.Exceptions;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.DTOs;
using MDMS.Domain.Common;
using MDMS.Domain.Configuration;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;

namespace MDMS.Application.UseCases.Bills;

public sealed class BillService : IBillService
{
    private static readonly Regex BillingMonthPattern = new(@"^\d{4}-(0[1-9]|1[0-2])$", RegexOptions.Compiled);

    private readonly IApplicationDbContext _db;
    private readonly IAsyncQueryableExecutor _executor;
    private readonly ICurrentUser _currentUser;
    private readonly BillingTariffOptions _tariffOptions;
    private readonly INotificationService? _notifications;

    public BillService(
        IApplicationDbContext db,
        IAsyncQueryableExecutor executor,
        ICurrentUser currentUser,
        BillingTariffOptions tariffOptions,
        INotificationService? notifications = null)
    {
        _db = db;
        _executor = executor;
        _currentUser = currentUser;
        _tariffOptions = tariffOptions;
        _notifications = notifications;
    }

    public async Task<BillDetailsDto> GenerateBillAsync(
        GenerateBillRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureCanGenerateBill();
        var (billingMonth, periodStartUtc, periodEndUtc) = ValidateRequest(request);

        var meter = await _executor.FirstOrDefaultAsync(
            _db.Meters
                .Where(m => m.Id == request.MeterId)
                .Select(m => new
                {
                    m.Id,
                    m.Code,
                    m.MeterNumber,
                    m.OwnerId,
                    OwnerName = m.Owner.Name,
                    m.ZoneId,
                    ZoneName = m.Zone.Name,
                    m.Status
                }),
            cancellationToken);

        if (meter is null)
        {
            throw new ResourceNotFoundException($"Meter '{request.MeterId}' was not found.");
        }

        if (meter.Status != MeterStatus.Active)
        {
            throw new DomainValidationException("Bills can only be generated for active meters.");
        }

        if (_currentUser.Role == UserRole.ZoneAdmin && meter.ZoneId != _currentUser.ZoneId)
        {
            throw new ForbiddenAccessException(
                "Zone administrators can only generate bills for meters in their assigned zone.");
        }

        var duplicateExists = await _executor.AnyAsync(
            _db.Bills.Where(b => b.MeterId == meter.Id && b.BillingMonth == billingMonth),
            cancellationToken);

        if (duplicateExists)
        {
            throw new DomainValidationException(
                "A bill has already been generated for this meter and billing period.",
                new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
                {
                    ["billingMonth"] = [$"A bill already exists for meter '{meter.MeterNumber}' for {billingMonth}."]
                });
        }

        var inPeriodReadings = await _executor.ToListAsync(
            _db.MeterReadings
                .Where(r => r.MeterId == meter.Id &&
                            r.ReadingTimestampUtc >= periodStartUtc &&
                            r.ReadingTimestampUtc < periodEndUtc)
                .OrderBy(r => r.ReadingTimestampUtc)
                .Select(r => new
                {
                    r.ReadingValue,
                    r.Consumption,
                    r.ReadingTimestampUtc
                }),
            cancellationToken);

        if (inPeriodReadings.Count == 0)
        {
            throw new DomainValidationException(
                "No meter readings were found for the selected billing period.",
                new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
                {
                    ["billingMonth"] = [$"No meter readings exist for meter '{meter.MeterNumber}' in {billingMonth}."]
                });
        }

        var priorReading = await _executor.FirstOrDefaultAsync(
            _db.MeterReadings
                .Where(r => r.MeterId == meter.Id && r.ReadingTimestampUtc < periodStartUtc)
                .OrderByDescending(r => r.ReadingTimestampUtc)
                .Select(r => new { r.ReadingValue }),
            cancellationToken);

        decimal openingReading;
        if (priorReading is not null)
        {
            openingReading = priorReading.ReadingValue;
        }
        else if (inPeriodReadings.Count >= 2)
        {
            openingReading = inPeriodReadings[0].ReadingValue;
        }
        else
        {
            throw new DomainValidationException(
                "At least two meter readings are required to calculate consumption for the billing period.",
                new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
                {
                    ["billingMonth"] = ["At least an opening and closing reading are required for the selected period."]
                });
        }

        var closingReading = inPeriodReadings[^1].ReadingValue;

        var tariff = new ProgressiveTariff(_tariffOptions);
        var consumption = Bill.CalculateConsumption(openingReading, closingReading);
        var generatedDate = DateOnly.FromDateTime(DateTime.UtcNow);

        var bill = new Bill(Guid.NewGuid())
        {
            UserId = meter.OwnerId,
            MeterId = meter.Id,
            BillingMonth = billingMonth,
            OpeningReading = Math.Round(openingReading, 3, MidpointRounding.AwayFromZero),
            ClosingReading = Math.Round(closingReading, 3, MidpointRounding.AwayFromZero),
            Units = consumption,
            GeneratedDate = generatedDate,
            PaidDate = null,
            Status = BillStatus.Pending
        };
        var breakdown = tariff.ApplyTo(bill);

        var dailyBreakdowns = new List<BillDay>();
        if (inPeriodReadings.Any(r => r.Consumption > 0m))
        {
            var cumulativeUnits = 0m;
            foreach (var day in inPeriodReadings
                .GroupBy(r => DateOnly.FromDateTime(r.ReadingTimestampUtc.UtcDateTime))
                .OrderBy(day => day.Key))
            {
                var dayConsumption = day.Sum(reading => reading.Consumption);
                var nextUnits = Math.Min(consumption, cumulativeUnits + Math.Max(0m, dayConsumption));
                dailyBreakdowns.Add(new BillDay(Guid.NewGuid())
                {
                    BillId = bill.Id,
                    Date = day.Key,
                    Reading = Math.Round(day.Max(reading => reading.ReadingValue), 3, MidpointRounding.AwayFromZero),
                    Consumption = Math.Round(dayConsumption, 3, MidpointRounding.AwayFromZero),
                    Cost = tariff.DailyBillCost(cumulativeUnits, nextUnits)
                });
                cumulativeUnits = nextUnits;
            }
        }

        await _db.ExecuteInTransactionAsync(async ct =>
        {
            var existsInTx = await _executor.AnyAsync(
                _db.Bills.Where(b => b.MeterId == meter.Id && b.BillingMonth == billingMonth),
                ct);
            if (existsInTx)
            {
                throw new DomainValidationException(
                    "A bill has already been generated for this meter and billing period.",
                    new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["billingMonth"] = [$"A bill already exists for meter '{meter.MeterNumber}' for {billingMonth}."]
                    });
            }

            bill.Code = (await _db.AllocateDisplayCodesAsync("B", 4, 1, ct))[0];

            var auditLog = AuditLogFactory.Create(
                _currentUser,
                "GenerateBill",
                "Bill",
                bill.Code,
                $"Generated bill {bill.Code} for meter {meter.MeterNumber} ({billingMonth}): {consumption} kWh, progressive slab total {bill.Amount}.");

            _db.AddEntity(bill);
            foreach (var day in dailyBreakdowns)
            {
                _db.AddEntity(day);
            }
            _db.AddEntity(auditLog);
            await _db.SaveChangesAsync(ct);
        }, cancellationToken);

        if (_notifications is not null)
        {
            await _notifications.NotifyAsync(new NotificationRequest(
                bill.UserId,
                NotificationEvent.BillGenerated,
                "Bill",
                bill.Id,
                "Bill generated",
                $"Bill for {bill.BillingMonth}: {bill.Units:F2} units, INR {bill.Amount:F2}. Due {bill.DueDate:dd MMM yyyy}."), cancellationToken);
        }

        var dayDtos = dailyBreakdowns
            .Select(d => new BillDayDto(d.Id, d.BillId, d.Date, d.Reading, d.Consumption, d.Cost))
            .ToArray();

        return new BillDetailsDto(
            bill.Id,
            bill.Code,
            bill.UserId,
            meter.OwnerName,
            bill.MeterId,
            meter.MeterNumber,
            bill.BillingMonth,
            bill.Units,
            bill.Amount,
            bill.GeneratedDate,
            bill.DueDate,
            bill.PaidDate,
            bill.Status,
            dayDtos,
            bill.OpeningReading,
            bill.ClosingReading,
            TariffBreakdown: breakdown);
    }

    private void EnsureCanGenerateBill()
    {
        if (!_currentUser.IsAuthenticated)
        {
            throw new ForbiddenAccessException("Authentication is required to generate bills.");
        }

        if (_currentUser.Role == UserRole.ZoneAdmin)
        {
            if (!_currentUser.ZoneId.HasValue || _currentUser.ZoneId.Value == Guid.Empty)
            {
                throw new ForbiddenAccessException("Zone administrator account is not assigned to a zone.");
            }

            return;
        }

        if (_currentUser.Role != UserRole.EnterpriseAdmin)
        {
            throw new ForbiddenAccessException("Only Zone or Enterprise administrators can generate bills.");
        }
    }

    private static (string BillingMonth, DateTimeOffset PeriodStartUtc, DateTimeOffset PeriodEndUtc) ValidateRequest(
        GenerateBillRequest request)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

        if (request.MeterId == Guid.Empty)
        {
            errors["meterId"] = ["Meter ID is required."];
        }

        var normalizedMonth = request.BillingMonth?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalizedMonth) || !BillingMonthPattern.IsMatch(normalizedMonth))
        {
            errors["billingMonth"] = ["Billing period must use YYYY-MM format."];
        }

        if (errors.Count > 0)
        {
            throw new DomainValidationException("Bill generation validation failed.", errors);
        }

        var year = int.Parse(normalizedMonth.AsSpan(0, 4), CultureInfo.InvariantCulture);
        var month = int.Parse(normalizedMonth.AsSpan(5, 2), CultureInfo.InvariantCulture);
        var periodStartUtc = new DateTimeOffset(year, month, 1, 0, 0, 0, TimeSpan.Zero);
        var periodEndUtc = periodStartUtc.AddMonths(1);

        return (normalizedMonth, periodStartUtc, periodEndUtc);
    }
}
