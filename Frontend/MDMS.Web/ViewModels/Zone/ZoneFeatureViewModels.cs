using System.ComponentModel.DataAnnotations;
using MDMS.Web.Models.Api;
using MDMS.Web.ViewModels.Shared;

namespace MDMS.Web.ViewModels.Zone;

public sealed record ZoneDashboardPageViewModel(
    string DataUrl,
    string InitialRange,
    IReadOnlyList<StatCardViewModel> StatCards,
    TimeRangeToggleViewModel RangeToggle,
    ChartCardViewModel ConsumptionChart)
{
    public static ZoneDashboardPageViewModel CreateLoading(string dataUrl, string initialRange = "week") =>
        new(
            dataUrl,
            initialRange,
            [
                new("Active meters", "—", "Loading active meter count...", Icon: "meters"),
                new("Average usage", "—", "Loading monthly comparison...", Icon: "consumption"),
                new("Pending alerts", "—", LinkUrl: "/zone/alerts", LinkLabel: "View alerts", Icon: "alerts")
            ],
            new("zone-consumption-range", [new("week", "Week"), new("month", "Month")], initialRange),
            new("zone-consumption-chart", "Zone consumption", ChartKind.Line, [], [], "Consumption for your zone."));
}

public sealed record ZoneDashboardDataViewModel(
    string ZoneName,
    string ZoneCode,
    string Location,
    string Today,
    IReadOnlyList<StatCardViewModel> StatCards,
    string Range,
    IReadOnlyList<string> Labels,
    IReadOnlyList<decimal> Values)
{
    public static ZoneDashboardDataViewModel FromApi(ZoneDashboardApiDto dto, string range)
    {
        var comparisonHint = dto.PreviousMonthConsumptionKwh > 0
            ? $"This month: {dto.CurrentMonthConsumptionKwh:N1} kWh vs {dto.PreviousMonthConsumptionKwh:N1} kWh last month"
            : $"This month: {dto.CurrentMonthConsumptionKwh:N1} kWh total across zone";

        return new(
            dto.ZoneName,
            dto.ZoneCode,
            dto.Location,
            DateTimeOffset.UtcNow.ToLocalTime().ToString("dddd, MMM d, yyyy"),
            [
                new("Active meters", $"{dto.ActiveMeters:N0} / {dto.TotalMeters:N0}", $"{dto.CustomerCount:N0} customers in zone", Icon: "meters"),
                new("Average usage", $"{dto.AverageUsageKwh:N1} kWh", comparisonHint, Icon: "consumption"),
                new("Pending alerts", dto.PendingAlerts.ToString("N0"), "Requires zone admin review", "/zone/alerts", "View alerts", Icon: "alerts")
            ],
            range,
            dto.ConsumptionTrend.Select(point => point.Label).ToArray(),
            dto.ConsumptionTrend.Select(point => point.Value).ToArray());
    }
}

public sealed record ZoneMetersPageViewModel(
    DataTableViewModel? Table = null,
    ErrorStateViewModel? Error = null,
    MeterCsvImportPanelViewModel? MeterImport = null,
    IReadOnlyList<BulkMeterOutcomeViewModel>? BulkOutcomes = null,
    string? BulkError = null);

public sealed class MeterCsvImportInput
{
    public string FileName { get; set; } = string.Empty;
    public List<MeterCsvImportRowInput> Rows { get; set; } = [];
}

public sealed class MeterCsvImportRowInput
{
    public string? MeterNumber { get; set; }
    public string? OwnerId { get; set; }
    public string? Address { get; set; }
    public string? InstalledDate { get; set; }
    public string? TariffCategory { get; set; }
    public string? LastReading { get; set; }
    public string? Status { get; set; }
}

public sealed record CsvImportRowErrorViewModel(int Row, string Column, string Message);

public sealed record MeterCsvImportPanelViewModel(
    MeterCsvImportInput Input,
    IReadOnlyList<CsvImportRowErrorViewModel> Errors,
    bool CanImport = true,
    int? ImportedCount = null,
    int? SkippedCount = null,
    string? Message = null);

public sealed record BulkMeterOutcomeViewModel(Guid MeterId, string MeterNumber, string Outcome, bool Succeeded);

public sealed class AddMeterInput : IValidatableObject
{
    private static readonly HashSet<string> AllowedTariffCategories =
        new(StringComparer.OrdinalIgnoreCase) { "Residential", "Commercial", "Industrial", "Agricultural" };

    private static readonly HashSet<string> AllowedStatuses =
        new(StringComparer.OrdinalIgnoreCase) { "Active", "Deactivated" };

    [Required(ErrorMessage = "Meter number is required.")]
    [StringLength(40, MinimumLength = 3, ErrorMessage = "Meter number must be between 3 and 40 characters.")]
    public string MeterNumber { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please select a customer in this zone.")]
    public Guid? OwnerId { get; set; }

    [Required(ErrorMessage = "Installation address is required.")]
    [StringLength(200, MinimumLength = 5, ErrorMessage = "Address must be between 5 and 200 characters.")]
    public string Address { get; set; } = string.Empty;

    [Required(ErrorMessage = "Installed date is required.")]
    [DataType(DataType.Date)]
    public DateOnly? InstalledDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);

    [Required(ErrorMessage = "Please select a tariff category.")]
    public string TariffCategory { get; set; } = "Residential";

    [Required(ErrorMessage = "Please select an initial status.")]
    public string Status { get; set; } = "Active";

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (OwnerId is null || OwnerId == Guid.Empty)
        {
            yield return new ValidationResult("Please select a customer in this zone.", [nameof(OwnerId)]);
        }

        if (InstalledDate is DateOnly installed && installed > DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)))
        {
            yield return new ValidationResult("Installed date cannot be in the future.", [nameof(InstalledDate)]);
        }

        if (!AllowedTariffCategories.Contains(TariffCategory))
        {
            yield return new ValidationResult("Select a valid tariff category.", [nameof(TariffCategory)]);
        }

        if (!AllowedStatuses.Contains(Status))
        {
            yield return new ValidationResult("Select a valid meter status.", [nameof(Status)]);
        }
    }
}

public sealed record AddMeterPageViewModel(
    AddMeterInput Form,
    IReadOnlyList<SelectOptionViewModel> OwnerOptions,
    string? NoticeMessage = null,
    ErrorStateViewModel? Error = null);

public sealed class EditMeterInput : IValidatableObject
{
    [Required(ErrorMessage = "Meter number is required.")]
    [StringLength(40, MinimumLength = 3, ErrorMessage = "Meter number must be between 3 and 40 characters.")]
    public string MeterNumber { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please select a customer in this zone.")]
    public Guid? OwnerId { get; set; }

    [Required(ErrorMessage = "Installation address is required.")]
    [StringLength(200, MinimumLength = 5, ErrorMessage = "Address must be between 5 and 200 characters.")]
    public string Address { get; set; } = string.Empty;

    [Required(ErrorMessage = "Installed date is required.")]
    [DataType(DataType.Date)]
    public DateOnly? InstalledDate { get; set; }

    [Required(ErrorMessage = "Please select a tariff category.")]
    public string TariffCategory { get; set; } = "Residential";

    [Range(typeof(decimal), "0", "79228162514264337593543950335", ErrorMessage = "Last reading cannot be negative.")]
    public decimal LastReading { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (OwnerId is null || OwnerId == Guid.Empty)
            yield return new ValidationResult("Please select a customer in this zone.", [nameof(OwnerId)]);

        if (InstalledDate is DateOnly installed && installed > DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)))
            yield return new ValidationResult("Installed date cannot be in the future.", [nameof(InstalledDate)]);

        if (!new[] { "Residential", "Commercial", "Industrial", "Agricultural" }.Contains(TariffCategory, StringComparer.OrdinalIgnoreCase))
            yield return new ValidationResult("Select a valid tariff category.", [nameof(TariffCategory)]);
    }
    public Guid ConcurrencyToken { get; set; }

}

public sealed record EditMeterPageViewModel(
    Guid MeterId,
    EditMeterInput Form,
    IReadOnlyList<SelectOptionViewModel> OwnerOptions,
    ErrorStateViewModel? Error = null);

public sealed class CustomerFormInput : IValidatableObject
{
    [Required(ErrorMessage = "Customer name is required.")]
    [StringLength(150, ErrorMessage = "Name must be 150 characters or fewer.")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email address is required.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(200, ErrorMessage = "Email must be 200 characters or fewer.")]
    public string Email { get; set; } = string.Empty;

    [StringLength(32, ErrorMessage = "Phone number must be 32 characters or fewer.")]
    public string? Phone { get; set; }

    public bool AddMeter { get; set; }

    [StringLength(40, MinimumLength = 3, ErrorMessage = "Meter number must be between 3 and 40 characters.")]
    public string? MeterNumber { get; set; }

    [StringLength(300, MinimumLength = 3, ErrorMessage = "Meter address must be between 3 and 300 characters.")]
    public string? MeterAddress { get; set; }

    [DataType(DataType.Date)]
    public DateOnly? MeterInstalledDate { get; set; }

    public string MeterTariffCategory { get; set; } = "Residential";

    [Range(typeof(decimal), "0", "79228162514264337593543950335", ErrorMessage = "Initial reading cannot be negative.")]
    public decimal? MeterInitialReading { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrWhiteSpace(Phone) && Phone.Trim().Length > 32)
            yield return new ValidationResult("Phone number must be 32 characters or fewer.", [nameof(Phone)]);

        if (AddMeter)
        {
            if (string.IsNullOrWhiteSpace(MeterNumber))
                yield return new ValidationResult("Meter number is required when adding a meter.", [nameof(MeterNumber)]);
            if (string.IsNullOrWhiteSpace(MeterAddress))
                yield return new ValidationResult("Meter address is required when adding a meter.", [nameof(MeterAddress)]);
            if (MeterInstalledDate is null)
                yield return new ValidationResult("Installation date is required when adding a meter.", [nameof(MeterInstalledDate)]);
            if (MeterInitialReading is null)
                yield return new ValidationResult("Initial reading is required when adding a meter.", [nameof(MeterInitialReading)]);
            if (MeterTariffCategory is not ("Residential" or "Commercial" or "Industrial"))
                yield return new ValidationResult("Select a valid meter tariff category.", [nameof(MeterTariffCategory)]);
        }
    }
    public Guid ConcurrencyToken { get; set; }

}

public sealed record CustomerFormPageViewModel(
    CustomerFormInput Form,
    Guid? CustomerId = null,
    ErrorStateViewModel? Error = null);

public sealed record MeterDetailsPageViewModel(
    MeterDetailsApiDto? Meter = null,
    ChartCardViewModel? UsageChart = null,
    DataTableViewModel? ReadingsTable = null,
    ErrorStateViewModel? Error = null);

public sealed record ZoneUsersPageViewModel(
    DataTableViewModel? Table = null,
    ErrorStateViewModel? Error = null,
    CustomerCsvImportPanelViewModel? CustomerImport = null);

public sealed class CustomerCsvImportInput
{
    public string FileName { get; set; } = string.Empty;
    public List<CustomerCsvImportRowInput> Rows { get; set; } = [];
}

public sealed class CustomerCsvImportRowInput
{
    public string? Name { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
}

public sealed record CustomerCsvImportPanelViewModel(
    CustomerCsvImportInput Input,
    IReadOnlyList<CsvImportRowErrorViewModel> Errors,
    bool CanImport = true,
    int? ImportedCount = null,
    int? SkippedCount = null,
    string? Message = null);

public sealed record ZoneReportsPageViewModel(
    DateOnly FromDate,
    DateOnly ToDate,
    Guid? SelectedMeterId,
    IReadOnlyList<SelectOptionViewModel> MeterOptions,
    ChartCardViewModel? TrendChart = null,
    DataTableViewModel? SummaryTable = null,
    string? ValidationMessage = null,
    ErrorStateViewModel? Error = null,
    bool IsLoading = false);

public sealed record ZoneAlertsPageViewModel(
    DataTableViewModel? Table = null,
    ErrorStateViewModel? Error = null,
    bool IsLoading = false);

public sealed record ZoneSettingsPageViewModel(
    ZoneSettingsInput? Form = null,
    string? ZoneName = null,
    ErrorStateViewModel? Error = null);

public sealed class ZoneSettingsInput : IValidatableObject
{
    [Required]
    public decimal? HighConsumptionThreshold { get; set; }
    [Required]
    public decimal? LowConsumptionThreshold { get; set; }
    public decimal? LowVoltageThreshold { get; set; }
    public decimal? HighVoltageThreshold { get; set; }
    public bool TamperAlertsEnabled { get; set; } = true;
    [Required, Range(1, 1440)]
    public int? AbnormalFrequencyMinutes { get; set; }
    [Required, Range(1, 720)]
    public int? InactiveMeterHours { get; set; }
    public bool EmailNotifications { get; set; } = true;
    public bool SmsNotifications { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (HighConsumptionThreshold is <= 0)
            yield return new("High consumption threshold must be greater than zero.", [nameof(HighConsumptionThreshold)]);
        if (LowConsumptionThreshold is < 0)
            yield return new("Low consumption threshold cannot be negative.", [nameof(LowConsumptionThreshold)]);
        else if (LowConsumptionThreshold >= HighConsumptionThreshold)
            yield return new("Low consumption threshold must be below the high threshold.", [nameof(LowConsumptionThreshold)]);

        if (LowVoltageThreshold is <= 0)
            yield return new("Low voltage threshold must be greater than zero.", [nameof(LowVoltageThreshold)]);
        else if (LowVoltageThreshold >= HighVoltageThreshold)
            yield return new("Low voltage threshold must be below the high threshold.", [nameof(LowVoltageThreshold)]);
        if (HighVoltageThreshold is <= 0)
            yield return new("High voltage threshold must be greater than zero.", [nameof(HighVoltageThreshold)]);
    }

    public UpdateZoneSettingsApiRequest ToRequest() => new(
        HighConsumptionThreshold!.Value, LowConsumptionThreshold!.Value, LowVoltageThreshold, HighVoltageThreshold,
        TamperAlertsEnabled, AbnormalFrequencyMinutes!.Value, InactiveMeterHours!.Value, EmailNotifications, SmsNotifications, ConcurrencyToken);

    public static ZoneSettingsInput FromSaved(ZoneSettingsApiDto settings) => new()
    {
        HighConsumptionThreshold = settings.HighConsumptionThreshold,
        LowConsumptionThreshold = settings.LowConsumptionThreshold,
        LowVoltageThreshold = settings.LowVoltageThreshold,
        HighVoltageThreshold = settings.HighVoltageThreshold,
        TamperAlertsEnabled = settings.TamperAlertsEnabled,
        AbnormalFrequencyMinutes = settings.AbnormalFrequencyMinutes,
        InactiveMeterHours = settings.InactiveMeterHours,
        EmailNotifications = settings.EmailNotifications,
        SmsNotifications = settings.SmsNotifications,
        ConcurrencyToken = settings.ConcurrencyToken
    };
    public Guid ConcurrencyToken { get; set; }

}

public sealed class GenerateZoneReportInput : IValidatableObject
{
    [Required(ErrorMessage = "Choose a start date.")]
    public DateOnly? FromDate { get; set; }

    [Required(ErrorMessage = "Choose an end date.")]
    public DateOnly? ToDate { get; set; }

    public List<Guid> MeterIds { get; set; } = [];

    [Required, RegularExpression("csv|pdf", ErrorMessage = "Choose CSV or PDF.")]
    public string Format { get; set; } = "csv";

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (FromDate.HasValue && ToDate.HasValue && FromDate.Value > ToDate.Value)
        {
            yield return new ValidationResult(
                "Start date must be on or before the end date.",
                [nameof(FromDate), nameof(ToDate)]);
        }

        if (MeterIds.Contains(Guid.Empty))
        {
            yield return new ValidationResult("Select meters assigned to this zone.", [nameof(MeterIds)]);
        }
    }
}

public sealed record GenerateZoneReportPageViewModel(
    GenerateZoneReportInput Form,
    IReadOnlyList<SelectOptionViewModel> MeterOptions,
    ErrorStateViewModel? Error = null);

public sealed record ZoneUserDetailsPageViewModel(
    CustomerDetailsApiDto? Customer = null,
    DataTableViewModel? MetersTable = null,
    ErrorStateViewModel? Error = null);
