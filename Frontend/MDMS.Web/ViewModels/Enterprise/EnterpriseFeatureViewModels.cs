using System.ComponentModel.DataAnnotations;
using MDMS.Web.Models.Api;
using MDMS.Web.ViewModels.Shared;

namespace MDMS.Web.ViewModels.Enterprise;

public sealed record EnterpriseDashboardPageViewModel(
    EnterpriseDashboardApiDto? Dashboard = null,
    ChartCardViewModel? ZoneConsumptionChart = null,
    IReadOnlyList<DataTableRowViewModel>? RecentAlerts = null,
    ErrorStateViewModel? Error = null,
    IReadOnlyList<ZoneMarkerApiDto>? ZoneMarkers = null,
    string? ZoneMarkerError = null,
    string? GoogleMapsApiKey = null,
    bool GoogleMapsEnabled = true);

public sealed class ZoneFormInput : IValidatableObject
{
    [Required, StringLength(150, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    public Guid? AdminId { get; set; }

    [StringLength(150)]
    public string? AdminName { get; set; }

    [EmailAddress, StringLength(200)]
    public string? AdminEmail { get; set; }

    [StringLength(32)]
    public string? AdminPhone { get; set; }

    [Required, StringLength(200, MinimumLength = 3)]
    public string Location { get; set; } = string.Empty;

    [Required, RegularExpression(@"^[0-9]{5,10}$", ErrorMessage = "Enter a valid 5–10 digit pincode.")]
    public string Pincode { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }

    [Range(-90d, 90d)]
    public double? Latitude { get; set; }

    [Range(-180d, 180d)]
    public double? Longitude { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (AdminId is Guid adminId && adminId == Guid.Empty)
        {
            yield return new ValidationResult("Select a valid zone administrator.", [nameof(AdminId)]);
        }
    }
    public Guid ConcurrencyToken { get; set; }

}

public sealed record ZoneFormPageViewModel(
    ZoneFormInput Form,
    IReadOnlyList<SelectOptionViewModel> AdminOptions,
    string Title,
    string ActionUrl,
    bool IsCreate = false,
    ErrorStateViewModel? Error = null);

public sealed record ZoneStatusPageViewModel(
    Guid ZoneId,
    string Status,
    ZoneImpactApiDto? Impact,
    string? ErrorMessage = null,
    Guid ConcurrencyToken = default)
{
    public string ActionLabel => Status == "Active" ? "Activate" : "Deactivate";
}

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

public sealed class EnterpriseMeterEditInput
{
    [Required, StringLength(64)]
    public string MeterNumber { get; set; } = string.Empty;
    [Required]
    public Guid? OwnerId { get; set; }
    [Required]
    public Guid? ZoneId { get; set; }
    [Required, StringLength(300)]
    public string Address { get; set; } = string.Empty;
    [Required, DataType(DataType.Date)]
    public DateOnly? InstalledDate { get; set; }
    [Required, RegularExpression("Residential|Commercial|Industrial")]
    public string TariffCategory { get; set; } = string.Empty;
    [Required, Range(typeof(decimal), "0", "79228162514264337593543950335")]
    public decimal? LastReading { get; set; }
    public Guid ConcurrencyToken { get; set; }

}

public sealed record EnterpriseMeterEditPageViewModel(
    Guid Id, EnterpriseMeterEditInput Form, IReadOnlyList<SelectOptionViewModel> Zones,
    IReadOnlyList<SelectOptionViewModel> Owners, ErrorStateViewModel? Error = null);

public sealed class EnterpriseUserEditInput
{
    [Required, StringLength(150)]
    public string Name { get; set; } = string.Empty;
    [Required, EmailAddress, StringLength(200)]
    public string Email { get; set; } = string.Empty;
    [StringLength(32)]
    public string? Phone { get; set; }
    public Guid? ZoneId { get; set; }
    public Guid ConcurrencyToken { get; set; }

}

public sealed record EnterpriseUserEditPageViewModel(
    Guid Id, string Code, string Role, EnterpriseUserEditInput Form, IReadOnlyList<SelectOptionViewModel> Zones,
    ErrorStateViewModel? Error = null);

public sealed record EnterpriseManagementStatusPageViewModel(
    string Resource, string? Name, string Status, string ActionUrl, string ListUrl, string? Error = null, Guid ConcurrencyToken = default)
{
    public string ActionLabel => Status == "Active" ? "Activate" : "Deactivate";
}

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
    bool IsLoading = false,
    string? Search = null,
    string? Sort = null,
    string? SortDirection = null);

public sealed record EnterpriseSettingsPageViewModel(
    EnterpriseSettingsInput? Form = null,
    ErrorStateViewModel? Error = null);

public sealed class EnterpriseSettingsInput
{
    [Required, Range(30, 3650)]
    public int? DataRetentionDays { get; set; }
    [Required, Range(1, 1440)]
    public int? AutoLogoutMinutes { get; set; }
    [Required, Range(30, 3650)]
    public int? AuditLogRetentionDays { get; set; }
    [Required, StringLength(64)]
    public string Timezone { get; set; } = string.Empty;
    [Required, StringLength(16)]
    public string DefaultLanguage { get; set; } = string.Empty;
    [Required, StringLength(16)]
    public string Currency { get; set; } = string.Empty;
    public bool DefaultEmailNotifications { get; set; } = true;
    public bool DefaultSmsNotifications { get; set; }

    public UpdateEnterpriseSettingsApiRequest ToRequest() => new(
        DataRetentionDays!.Value, AutoLogoutMinutes!.Value, AuditLogRetentionDays!.Value,
        Timezone, DefaultLanguage, Currency, DefaultEmailNotifications, DefaultSmsNotifications, ConcurrencyToken);

    public static EnterpriseSettingsInput FromSaved(EnterpriseSettingsApiDto settings) => new()
    {
        DataRetentionDays = settings.DataRetentionDays,
        AutoLogoutMinutes = settings.AutoLogoutMinutes,
        AuditLogRetentionDays = settings.AuditLogRetentionDays,
        Timezone = settings.Timezone,
        DefaultLanguage = settings.DefaultLanguage,
        Currency = settings.Currency,
        DefaultEmailNotifications = settings.DefaultEmailNotifications,
        DefaultSmsNotifications = settings.DefaultSmsNotifications,
        ConcurrencyToken = settings.ConcurrencyToken
    };
    public Guid ConcurrencyToken { get; set; }

}

