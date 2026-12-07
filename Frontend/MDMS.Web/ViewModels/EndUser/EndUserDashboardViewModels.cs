using System.Globalization;
using MDMS.Web.Models.Api;
using MDMS.Web.Resources;
using MDMS.Web.ViewModels.Shared;
using Microsoft.Extensions.Localization;

namespace MDMS.Web.ViewModels.EndUser;

public sealed record EndUserDashboardPageViewModel(
    string DataUrl,
    string InitialRange,
    IReadOnlyList<StatCardViewModel> StatCards,
    ChartCardViewModel ConsumptionChart,
    TimeRangeToggleViewModel RangeToggle)
{
    public static EndUserDashboardPageViewModel CreateLoading(string dataUrl)
    {
        var ranges = new[]
        {
            new TimeRangeOptionViewModel("day", "Day"),
            new TimeRangeOptionViewModel("week", "Week"),
            new TimeRangeOptionViewModel("month", "Month"),
            new TimeRangeOptionViewModel("year", "Year")
        };

        return new EndUserDashboardPageViewModel(
            dataUrl,
            "month",
            [
                new StatCardViewModel("Current consumption", "—", "Loading", Icon: "consumption"),
                new StatCardViewModel("This month's bill", "—", "Loading", Icon: "bills"),
                new StatCardViewModel("Outstanding balance", "—", "Loading", Icon: "balance"),
                new StatCardViewModel("Last payment", "—", "Loading", Icon: "payment")
            ],
            new ChartCardViewModel(
                "end-user-consumption-chart",
                "Consumption overview",
                ChartKind.Line,
                [],
                [new ChartDatasetViewModel("Consumption (kWh)", [])]),
            new TimeRangeToggleViewModel("end-user-consumption-range", ranges, "month"));
    }
}

public sealed record EndUserDashboardDataViewModel(
    string CustomerName,
    string Today,
    string ZoneName,
    string LastSynced,
    string SourceMeterNumber,
    IReadOnlyList<StatCardViewModel> StatCards,
    string Range,
    IReadOnlyList<string> Labels,
    IReadOnlyList<decimal> Values)
{
    public static EndUserDashboardDataViewModel FromApi(
        EndUserDashboardApiDto dashboard,
        string range,
        IStringLocalizer<SharedResource> localizer)
    {
        var displayCulture = CultureInfo.CurrentCulture;
        var hasCurrentMonthBill = dashboard.CurrentMonthBillDueDate.HasValue;
        var dueDate = dashboard.CurrentMonthBillDueDate is { } due
            ? localizer["Due {0}", due.ToString("d MMM yyyy", displayCulture)].Value
            : null;
        var lastPaymentValue = dashboard.LastPaymentAmount is { } amount
            ? FormatCurrency(amount)
            : localizer["No payment recorded"].Value;
        var lastPaymentHint = dashboard.LastPaymentAmount.HasValue
            ? dashboard.LastPaymentDate is { } paidOn
                ? $"Paid on {paidOn.ToString("d MMM yyyy", displayCulture)}"
                : localizer["Payment date unavailable"].Value
            : null;

        var statCards = new[]
        {
            new StatCardViewModel(
                "Current consumption",
                $"{dashboard.CurrentConsumptionKwh.ToString("N1", displayCulture)} kWh",
                Icon: "consumption"),
            new StatCardViewModel(
                "This month's bill",
                hasCurrentMonthBill
                    ? FormatCurrency(dashboard.CurrentMonthBillAmount)
                    : localizer["No bill issued"].Value,
                dueDate,
                Icon: "bills"),
            new StatCardViewModel(
                "Outstanding balance",
                FormatCurrency(dashboard.OutstandingBalance),
                Icon: "balance"),
            new StatCardViewModel(
                "Last payment",
                lastPaymentValue,
                lastPaymentHint,
                Icon: "payment")
        };

        var trend = dashboard.ConsumptionTrend ?? [];
        return new EndUserDashboardDataViewModel(
            dashboard.CustomerName,
            DateOnly.FromDateTime(DateTime.Today).ToString("D", displayCulture),
            dashboard.ZoneName,
            dashboard.LastSyncedAtUtc?.ToLocalTime().ToString("g", displayCulture) ?? "Not available",
            dashboard.SourceMeterNumber,
            statCards,
            range,
            trend.Select(point => point.Label).ToArray(),
            trend.Select(point => point.Value).ToArray());
    }

    private static string FormatCurrency(decimal value) => value.ToString("C", CultureInfo.CurrentCulture);
}
