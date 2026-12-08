using System.ComponentModel.DataAnnotations;
using MDMS.Web.Models.Api;
using MDMS.Web.ViewModels.Shared;

namespace MDMS.Web.ViewModels.Billing;

public sealed record BillingMeterOptionViewModel(Guid Id, string Label);

public sealed class GenerateBillInput
{
    [Required(ErrorMessage = "Select a meter.")]
    public Guid? MeterId { get; set; }

    [Required(ErrorMessage = "Enter a billing period in YYYY-MM format.")]
    [RegularExpression(@"^\d{4}-(0[1-9]|1[0-2])$", ErrorMessage = "Billing period must use YYYY-MM format.")]
    public string BillingMonth { get; set; } = DateTime.UtcNow.AddMonths(-1).ToString("yyyy-MM");
}

public sealed record BillingManagementPageViewModel(
    GenerateBillInput Form,
    IReadOnlyList<BillingMeterOptionViewModel> MeterOptions,
    TariffApiDto? ActiveTariff = null,
    DataTableViewModel? Table = null,
    string? SuccessMessage = null,
    string? ActionError = null,
    ErrorStateViewModel? Error = null);

public sealed record BillingDetailsPageViewModel(
    BillDetailsApiDto? Bill = null,
    DataTableViewModel? DailyTable = null,
    ErrorStateViewModel? Error = null,
    string BackUrl = "/billing");
