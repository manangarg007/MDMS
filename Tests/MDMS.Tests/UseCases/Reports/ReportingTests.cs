using System.Text;
using MDMS.API.Controllers;
using MDMS.API.Reports;
using MDMS.Application.Common.Exceptions;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using MDMS.Application.UseCases.AuditLogs;
using MDMS.Application.UseCases.Bills;
using MDMS.Application.UseCases.Meters;
using MDMS.Application.UseCases.Reports;
using MDMS.Application.UseCases.Zones;
using MDMS.Domain.Common;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace MDMS.Tests.UseCases.Reports;

public sealed class ReportingTests
{
    private static readonly DateOnly January = new(2026, 1, 1);
    private static readonly DateTimeOffset Timestamp = new(2026, 1, 1, 6, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ZoneMarkers_UseScopedCustomerAlertAndMonthlyReadingTotals()
    {
        var data = new ReportDatabase();
        data.Zone.Latitude = 12.9;
        data.Zone.Longitude = 77.6;
        data.Owner.Role = UserRole.EndUser;
        data.Zone.Users.Add(data.Owner);
        data.Zone.Users.Add(new User(Guid.NewGuid()) { Role = UserRole.ZoneAdmin });
        var now = DateTimeOffset.UtcNow;
        var start = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);
        data.Readings.AddRange([
            Reading(data.Meter, start, 18),
            Reading(data.Meter, start, 6, "Hourly interval snapshot"),
            Reading(data.Meter, start.AddDays(1), 4, "Hourly interval snapshot"),
            Reading(data.Meter, start.AddSeconds(-1), 200),
            Reading(data.OtherMeter, start, 99)
        ]);
        data.AlertStore.AddRange([
            new Alert(Guid.NewGuid()) { ZoneId = data.Zone.Id, Severity = AlertSeverity.Critical, Status = AlertStatus.Pending },
            new Alert(Guid.NewGuid()) { ZoneId = data.Zone.Id, Severity = AlertSeverity.Critical, Status = AlertStatus.Resolved },
            new Alert(Guid.NewGuid()) { ZoneId = data.OtherZone.Id, Severity = AlertSeverity.Critical, Status = AlertStatus.Acknowledged }
        ]);

        var enterprise = await new ZoneMarkerReadService(data, new Executor(),
            new Reporter(UserRole.EnterpriseAdmin)).GetMarkersAsync();
        var assigned = await new ZoneMarkerReadService(data, new Executor(),
            new Reporter(UserRole.ZoneAdmin, ZoneId: data.Zone.Id)).GetMarkersAsync();
        var north = Assert.Single(assigned);
        var south = Assert.Single(enterprise, marker => marker.Id == data.OtherZone.Id);

        Assert.Equal(2, enterprise.Count);
        Assert.Equal(new ZoneMarkerDto(data.Zone.Id, "North", 12.9, 77.6, 1, 22m, 1), north);
        Assert.Contains(north, enterprise);
        Assert.Null(south.Latitude);
        Assert.Null(south.Longitude);
        Assert.Equal(0, south.CustomerCount);
        Assert.Equal(99m, south.MonthlyConsumptionKwh);
        Assert.Equal(1, south.CriticalAlertCount);
    }

    [Theory]
    [InlineData(UserRole.EndUser)]
    [InlineData(UserRole.ZoneAdmin)]
    public async Task ZoneMarkers_RejectsEndUsersAndZoneAdminsWithoutAnAssignment(UserRole role)
    {
        var service = new ZoneMarkerReadService(new ReportDatabase(), new Executor(), new Reporter(role));
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => service.GetMarkersAsync());
    }

    [Theory]
    [InlineData(ChartTimeRange.Day, 1, 1, 24, 6, 4)]
    [InlineData(ChartTimeRange.Week, 1, 7, 7, 0, 9)]
    [InlineData(ChartTimeRange.Month, 1, 31, 5, 4, 7)]
    [InlineData(ChartTimeRange.Year, 12, 31, 12, 11, 11)]
    public async Task Consumption_FillsFixedBucketsAndCountsOneRepresentationPerMeterDay(
        ChartTimeRange range, int endMonth, int endDay, int bucketCount, int sampleIndex, int sampleValue)
    {
        var data = new ReportDatabase();
        data.Readings.AddRange([
            Reading(data.Meter, Timestamp, 4, "Hourly interval snapshot"),
            Reading(data.Meter, Timestamp.AddHours(12), 9),
            Reading(data.Meter, Timestamp.AddDays(30), 7),
            Reading(data.Meter, Timestamp.AddMonths(11), 11),
            Reading(data.OtherMeter, Timestamp, 99)
        ]);
        var service = new ConsumptionReportService(data, new Executor(),
            new Reporter(UserRole.ZoneAdmin, ZoneId: data.Zone.Id));

        var result = await service.GetConsumptionAsync(
            new(January, new DateOnly(2026, endMonth, endDay), range, null, null));

        Assert.Equal(data.Zone.Id, result.ZoneId);
        Assert.Equal(bucketCount, result.Buckets.Count);
        Assert.Equal(sampleValue, result.Buckets[sampleIndex].Value);
        Assert.Contains(result.Buckets, bucket => bucket.Value == 0);
        Assert.DoesNotContain(result.Buckets, bucket => bucket.Value >= 99);
    }

    [Fact]
    public async Task Consumption_RejectsInvalidPeriodsAndMetersOutsideScope()
    {
        var data = new ReportDatabase();
        var service = new ConsumptionReportService(data, new Executor(),
            new Reporter(UserRole.EndUser, data.Owner.Id, data.Zone.Id));
        await Assert.ThrowsAsync<DomainValidationException>(() => service.GetConsumptionAsync(
            new(January, January.AddDays(1), ChartTimeRange.Week, null, null)));
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => service.GetConsumptionAsync(
            new(January, January, ChartTimeRange.Day, data.OtherMeter.Id, null)));
    }

    [Fact]
    public async Task DayConsumption_DoesNotPresentADailyTotalAsAnHourlyReading()
    {
        var data = new ReportDatabase();
        data.Readings.Add(Reading(data.Meter, Timestamp, 9));
        var service = new ConsumptionReportService(data, new Executor(),
            new Reporter(UserRole.ZoneAdmin, ZoneId: data.Zone.Id));

        var result = await service.GetConsumptionAsync(new(January, January, ChartTimeRange.Day, null, null));

        Assert.Equal(24, result.Buckets.Count);
        Assert.All(result.Buckets, bucket => Assert.Equal(0, bucket.Value));
    }

    [Fact]
    public async Task AuditExport_AppliesFiltersAndRequiresEnterpriseRole()
    {
        var data = new ReportDatabase();
        data.Logs.AddRange([
            new AuditLog(Guid.NewGuid()) { Code = "MATCH", Resource = "Meter", TimestampUtc = Timestamp },
            new AuditLog(Guid.NewGuid()) { Code = "WRONG-RESOURCE", Resource = "Zone", TimestampUtc = Timestamp },
            new AuditLog(Guid.NewGuid()) { Code = "OUTSIDE-PERIOD", Resource = "Meter", TimestampUtc = Timestamp.AddDays(1) }
        ]);
        var audit = new AuditLogReadService(data, new Executor());
        var enterprise = new Reporter(UserRole.EnterpriseAdmin);
        var zone = new Reporter(UserRole.ZoneAdmin, ZoneId: data.Zone.Id);
        var adminController = new ReportsController(new ConsumptionReportService(data, new Executor(), enterprise), audit, enterprise);
        var zoneController = AttachProblems(new ReportsController(new ConsumptionReportService(data, new Executor(), zone), audit, zone));

        var result = Assert.IsType<FileContentResult>(await adminController.ExportAuditLogs(
            fromUtc: Timestamp, toUtc: Timestamp, resource: "meter"));
        var csv = Encoding.UTF8.GetString(result.FileContents);
        Assert.Contains("MATCH", csv);
        Assert.DoesNotContain("WRONG-RESOURCE", csv);
        Assert.DoesNotContain("OUTSIDE-PERIOD", csv);

        var forbidden = Assert.IsType<ObjectResult>(await zoneController.ExportAuditLogs());
        Assert.Equal(403, forbidden.StatusCode);
    }

    [Fact]
    public void AuditCsv_EscapesSpreadsheetFormulasAndQuotes()
    {
        var log = new AuditLogDto(Guid.NewGuid(), "=code", Timestamp, null, "+user", "-action", "Meter",
            "@id", AuditLogStatus.Success, "notes, with \"quotes\"");
        var csv = Encoding.UTF8.GetString(ReportDocuments.AuditCsv([log]));

        Assert.Contains("\"'=code\"", csv);
        Assert.Contains("\"'+user\"", csv);
        Assert.Contains("\"'-action\"", csv);
        Assert.Contains("\"'@id\"", csv);
        Assert.Contains("\"notes, with \"\"quotes\"\"\"", csv);
    }

    [Fact]
    public void AuditPdf_IncludesMetadataAndCrossReferencesAllPages()
    {
        var log = new AuditLogDto(Guid.NewGuid(), "LOG001", Timestamp, null, "Operator", "Update",
            "Meter", "MTR1", AuditLogStatus.Success, "Stored details");
        var pdf = Encoding.Latin1.GetString(ReportDocuments.AuditPdf(
            Enumerable.Repeat(log, 60).ToArray(), new AuditLogQueryParams(Resource: "Meter"), Timestamp));

        Assert.StartsWith("%PDF-1.4", pdf);
        Assert.Contains("Period: 2026-01-01", pdf);
        Assert.Contains("Generated: 2026-01-01 06:00:00 UTC", pdf);
        Assert.Contains("Enterprise | Resource: Meter", pdf);
        AssertPdfCrossReferences(pdf);
    }

    [Fact]
    public async Task BillPdf_UsesStoredRowsAndChecksOwnerAndZone()
    {
        var data = new ReportDatabase();
        var bill = new Bill(Guid.NewGuid())
        {
            Code = "BILL01", UserId = data.Owner.Id, User = data.Owner,
            MeterId = data.Meter.Id, Meter = data.Meter, BillingMonth = "2026-01",
            GeneratedDate = January, DueDate = January.AddDays(20), Amount = 123.45m
        };
        data.BillStore.Add(bill);
        data.DayStore.Add(new BillDay(Guid.NewGuid()) { BillId = bill.Id, Date = January, Cost = 8.19m });
        var executor = new Executor();
        BillsController Controller(Reporter reporter) => AttachProblems(new BillsController(
            new BillReadService(data, executor), new MeterReadService(data, executor), reporter));

        var allowed = await Controller(new(UserRole.EndUser, data.Owner.Id)).GetBillPdf(bill.Id);
        var file = Assert.IsType<FileContentResult>(allowed);
        var pdf = Encoding.Latin1.GetString(file.FileContents);
        Assert.Equal("application/pdf", file.ContentType);
        Assert.Contains("Period: 2026-01", pdf);
        Assert.Contains("Zone: North", pdf);
        Assert.Contains("Meter: MTR1", pdf);
        Assert.Contains("123.45", pdf);
        Assert.Contains("8.19", pdf);
        AssertPdfCrossReferences(pdf);

        var otherOwner = await Controller(new(UserRole.EndUser, Guid.NewGuid())).GetBillPdf(bill.Id);
        var otherZone = await Controller(new(UserRole.ZoneAdmin, ZoneId: data.OtherZone.Id)).GetBillPdf(bill.Id);
        Assert.Equal(403, Assert.IsType<ObjectResult>(otherOwner).StatusCode);
        Assert.Equal(403, Assert.IsType<ObjectResult>(otherZone).StatusCode);
    }

    private static void AssertPdfCrossReferences(string pdf)
    {
        var marker = pdf.LastIndexOf("startxref\n", StringComparison.Ordinal);
        var xref = int.Parse(pdf[(marker + "startxref\n".Length)..].Split('\n')[0]);
        var entries = pdf[xref..].Split('\n');
        Assert.Equal("xref", entries[0]);
        var count = int.Parse(entries[1].Split(' ')[1]);
        for (var id = 1; id < count; id++)
        {
            var offset = int.Parse(entries[id + 2][..10]);
            Assert.StartsWith($"{id} 0 obj", pdf[offset..]);
        }
    }

    private static T AttachProblems<T>(T controller) where T : ControllerBase
    {
        var services = new ServiceCollection().AddLogging().AddControllers().Services.BuildServiceProvider();
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { RequestServices = services }
        };
        return controller;
    }

    private static MeterReading Reading(Meter meter, DateTimeOffset date, decimal value, string? notes = null) =>
        new(Guid.NewGuid())
        {
            MeterId = meter.Id, Meter = meter, ReadingTimestampUtc = date, Consumption = value, Notes = notes
        };

    private sealed record Reporter(UserRole? Role, Guid? UserId = null, Guid? ZoneId = null) : ICurrentUser
    {
        public bool IsAuthenticated => true;
        public string UserName => "Reporter";
    }

    private sealed class ReportDatabase : IApplicationDbContext
    {
        public Zone Zone { get; } = new(Guid.NewGuid()) { Name = "North" };
        public Zone OtherZone { get; } = new(Guid.NewGuid()) { Name = "South" };
        public User Owner { get; } = new(Guid.NewGuid()) { Name = "Account owner" };
        public Meter Meter { get; }
        public Meter OtherMeter { get; }
        public List<MeterReading> Readings { get; } = [];
        public List<AuditLog> Logs { get; } = [];
        public List<Alert> AlertStore { get; } = [];
        public List<Bill> BillStore { get; } = [];
        public List<BillDay> DayStore { get; } = [];

        public ReportDatabase()
        {
            Meter = new Meter(Guid.NewGuid())
            {
                MeterNumber = "MTR1", ZoneId = Zone.Id, Zone = Zone, OwnerId = Owner.Id, Owner = Owner
            };
            OtherMeter = new Meter(Guid.NewGuid())
            {
                MeterNumber = "MTR2", ZoneId = OtherZone.Id, Zone = OtherZone, OwnerId = Guid.NewGuid()
            };
        }

        public IQueryable<User> Users => new[] { Owner }.AsQueryable();
        public IQueryable<Zone> Zones => new[] { Zone, OtherZone }.AsQueryable();
        public IQueryable<Meter> Meters => new[] { Meter, OtherMeter }.AsQueryable();
        public IQueryable<MeterReading> MeterReadings => Readings.AsQueryable();
        public IQueryable<Bill> Bills => BillStore.AsQueryable();
        public IQueryable<BillDay> BillDays => DayStore.AsQueryable();
        public IQueryable<AuditLog> AuditLogs => Logs.AsQueryable();
        public IQueryable<Alert> Alerts => AlertStore.AsQueryable();
        public IQueryable<Notification> Notifications => Empty<Notification>();
        public IQueryable<ZoneSettings> ZoneSettings => Empty<ZoneSettings>();
        public IQueryable<EnterpriseSettings> EnterpriseSettings => Empty<EnterpriseSettings>();
        public IQueryable<UserNotificationPreference> UserNotificationPreferences => Empty<UserNotificationPreference>();
        public IQueryable<PasswordResetToken> PasswordResetTokens => Empty<PasswordResetToken>();
        public IQueryable<MailMessage> MailMessages => Empty<MailMessage>();
        public void AddEntity<TEntity>(TEntity entity) where TEntity : class => throw new NotSupportedException();
        public void UpdateEntity<TEntity>(TEntity entity) where TEntity : class => throw new NotSupportedException();
        public void RemoveEntity<TEntity>(TEntity entity) where TEntity : class => throw new NotSupportedException();
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        private static IQueryable<T> Empty<T>() => Array.Empty<T>().AsQueryable();
    }

    private sealed class Executor : IAsyncQueryableExecutor
    {
        public Task<int> CountAsync<T>(IQueryable<T> query, CancellationToken cancellationToken = default) =>
            Task.FromResult(query.Count());
        public Task<List<T>> ToListAsync<T>(IQueryable<T> query, CancellationToken cancellationToken = default) =>
            Task.FromResult(query.ToList());
        public Task<T?> FirstOrDefaultAsync<T>(IQueryable<T> query, CancellationToken cancellationToken = default) =>
            Task.FromResult(query.FirstOrDefault());
        public Task<bool> AnyAsync<T>(IQueryable<T> query, CancellationToken cancellationToken = default) =>
            Task.FromResult(query.Any());
    }
}
