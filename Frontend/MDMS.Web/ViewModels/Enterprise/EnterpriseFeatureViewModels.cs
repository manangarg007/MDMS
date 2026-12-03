using System.ComponentModel.DataAnnotations;
using MDMS.Web.Models.Api;
using MDMS.Web.ViewModels.Shared;

namespace MDMS.Web.ViewModels.Enterprise;

public sealed record EnterpriseDashboardPageViewModel(
    EnterpriseDashboardApiDto? Dashboard = null,
    ChartCardViewModel? ZoneConsumptionChart = null,
    IReadOnlyList<DataTableRowViewModel>? RecentAlerts = null,
    ErrorStateViewModel? Error = null);

public sealed class ZoneFormInput : IValidatableObject
{
    [Required, StringLength(100, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Select a zone administrator.")]
    public Guid? AdminId { get; set; }

    [Required, StringLength(150, MinimumLength = 3)]
    public string Location { get; set; } = string.Empty;

    [Required, RegularExpression(@"^[0-9]{5,10}$", ErrorMessage = "Enter a valid 5–10 digit pincode.")]
    public string Pincode { get; set; } = string.Empty;

    [StringLength(500)]
    public string Description { get; set; } = string.Empty;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (AdminId is Guid adminId && adminId == Guid.Empty)
        {
            yield return new ValidationResult("Select a valid zone administrator.", [nameof(AdminId)]);
        }
    }
}

public sealed record ZoneFormPageViewModel(
    ZoneFormInput Form,
    IReadOnlyList<SelectOptionViewModel> AdminOptions,
    string Title,
    string ActionUrl,
    string? NoticeMessage = null,
    ErrorStateViewModel? Error = null);

public sealed record ZoneDetailsPageViewModel(
    ZoneDetailsApiDto? Zone = null,
    DataTableViewModel? MetersTable = null,
    DataTableViewModel? UsersTable = null,
    bool ShowUsers = false,
    ErrorStateViewModel? Error = null);

public sealed record EnterpriseMetersPageViewModel(
    DataTableViewModel? Table = null,
    ChartCardViewModel? ConsumptionChart = null,
    ErrorStateViewModel? Error = null);

public sealed record EnterpriseUsersPageViewModel(
    DataTableViewModel? Table = null,
    ChartCardViewModel? UserStatusChart = null,
    int SelectedYear = 0,
    IReadOnlyList<int>? AvailableYears = null,
    string SelectedRole = "ZoneAdmin",
    ErrorStateViewModel? Error = null);

public sealed record EnterpriseReportsPageViewModel(
    string SelectedPeriod = "Month",
    ChartCardViewModel? ConsumptionChart = null,
    ErrorStateViewModel? Error = null,
    bool IsLoading = false);

public sealed record EnterpriseAlertsPageViewModel(
    DataTableViewModel? Table = null,
    ErrorStateViewModel? Error = null,
    bool IsLoading = false);

public sealed record EnterpriseAuditLogsPageViewModel(
    DataTableViewModel? Table = null,
    IReadOnlyList<SelectOptionViewModel>? UserOptions = null,
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    Guid? SelectedUserId = null,
    string? SelectedStatus = null,
    string? ValidationMessage = null,
    ErrorStateViewModel? Error = null,
    bool IsLoading = false);

public sealed record EnterpriseSettingsPageViewModel(
    EnterpriseSettingsApiDto? Settings = null,
    ErrorStateViewModel? Error = null,
    bool IsLoading = false);

