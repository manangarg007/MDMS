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
