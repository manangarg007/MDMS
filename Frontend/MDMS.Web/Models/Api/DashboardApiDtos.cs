namespace MDMS.Web.Models.Api;

public sealed record EndUserDashboardApiDto
{
    public Guid UserId { get; init; }
    public string CustomerName { get; init; } = string.Empty;
    public string ZoneName { get; init; } = string.Empty;
    public string SourceMeterNumber { get; init; } = string.Empty;
    public DateTimeOffset? LastSyncedAtUtc { get; init; }
    public decimal CurrentConsumptionKwh { get; init; }
    public decimal CurrentMonthBillAmount { get; init; }
    public DateOnly? CurrentMonthBillDueDate { get; init; }
    public decimal OutstandingBalance { get; init; }
    public decimal? LastPaymentAmount { get; init; }
    public DateOnly? LastPaymentDate { get; init; }
    public IReadOnlyList<DashboardTrendPointApiDto> ConsumptionTrend { get; init; } = [];
}

public sealed record DashboardTrendPointApiDto(
    string Label,
    decimal Value,
    decimal? PreviousValue = null);

public sealed record ZoneDashboardAlertApiDto(
    Guid Id,
    string Code,
    string Title,
    string Severity,
    string Status,
    DateTimeOffset CreatedAtUtc);

public sealed record ZoneDashboardApiDto
{
    public Guid ZoneId { get; init; }
    public string ZoneCode { get; init; } = string.Empty;
    public string ZoneName { get; init; } = string.Empty;
    public string Location { get; init; } = string.Empty;
    public int ActiveMeters { get; init; }
    public int TotalMeters { get; init; }
    public int CustomerCount { get; init; }
    public decimal AverageUsageKwh { get; init; }
    public decimal CurrentMonthConsumptionKwh { get; init; }
    public decimal PreviousMonthConsumptionKwh { get; init; }
    public int PendingAlerts { get; init; }
    public IReadOnlyList<DashboardTrendPointApiDto> ConsumptionTrend { get; init; } = [];
    public IReadOnlyList<ZoneDashboardAlertApiDto> RecentAlerts { get; init; } = [];
}
