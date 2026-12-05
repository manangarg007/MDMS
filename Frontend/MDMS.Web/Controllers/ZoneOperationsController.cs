using System.Globalization;
using System.Security.Claims;
using MDMS.Web.Models.Api;
using MDMS.Web.Services.ApiClient;
using MDMS.Web.ViewModels.Shared;
using MDMS.Web.ViewModels.Zone;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace MDMS.Web.Controllers;

[Route("zone")]
[Authorize(Roles = "ZoneAdmin")]
public sealed class ZoneOperationsController : Controller
{
    private const int DefaultPageSize = 10;
    private const int ApiPageSize = 100;
    private readonly IZoneOperationsApiClient _apiClient;
    private readonly ILogger<ZoneOperationsController> _logger;

    public ZoneOperationsController(
        IZoneOperationsApiClient apiClient,
        ILogger<ZoneOperationsController> logger)
    {
        _apiClient = apiClient;
        _logger = logger;
    }

    [HttpGet("reports")]
    public async Task<IActionResult> Reports(
        [FromQuery(Name = "filters[fromDate]")] DateOnly? fromDate = null,
        [FromQuery(Name = "filters[toDate]")] DateOnly? toDate = null,
        [FromQuery(Name = "filters[meterId]")] Guid? meterId = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = DefaultPageSize,
        [FromQuery] string? search = null,
        [FromQuery] string? sort = null,
        [FromQuery] string? dir = null,
        CancellationToken cancellationToken = default)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var selectedFrom = fromDate ?? today.AddDays(-30);
        var selectedTo = toDate ?? today;
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, ApiPageSize);
        var selectedSort = NormalizeReportSort(sort);
        var direction = string.Equals(dir, "desc", StringComparison.OrdinalIgnoreCase) ? "desc" : "asc";

        if (!TryGetZoneId(out var zoneId))
        {
            return View("~/Views/Zone/ReportsAnalytics.cshtml", new ZoneReportsPageViewModel(
                selectedFrom, selectedTo, meterId, [], Error: CreateError(
                    "Your assigned zone could not be identified. Please sign in again.", "/zone/reports")));
        }

        if (selectedFrom > selectedTo)
        {
            return View("~/Views/Zone/ReportsAnalytics.cshtml", new ZoneReportsPageViewModel(
                selectedFrom, selectedTo, meterId, await LoadMeterOptionsAsync(zoneId, cancellationToken),
                ValidationMessage: "Start date must be on or before the end date."));
        }

        var meterPageResult = await _apiClient.GetMetersAsync(
            zoneId, page, pageSize, search, selectedSort, direction, cancellationToken);
        if (!meterPageResult.Success || meterPageResult.Value is null)
        {
            return View("~/Views/Zone/ReportsAnalytics.cshtml", new ZoneReportsPageViewModel(
                selectedFrom, selectedTo, meterId, [], Error: CreateError(
                    meterPageResult.Message ?? "Meters for this zone could not be loaded.", "/zone/reports")));
        }

        var allMetersResult = await LoadAllZoneMetersAsync(zoneId, cancellationToken);
        if (!allMetersResult.Success || allMetersResult.Value is null)
        {
            return View("~/Views/Zone/ReportsAnalytics.cshtml", new ZoneReportsPageViewModel(
                selectedFrom, selectedTo, meterId, [], Error: CreateError(
                    allMetersResult.Message ?? "Meters for this zone could not be loaded.", "/zone/reports")));
        }

        var allMeters = allMetersResult.Value;
        var meterOptions = ToMeterOptions(allMeters);
        var tableMeters = meterPageResult.Value.Items;
        IReadOnlyList<MeterApiDto> trendMeters = allMeters;
        var reportPage = meterPageResult.Value.Page;
        var reportPageSize = meterPageResult.Value.PageSize;
        var totalMeters = meterPageResult.Value.TotalCount;

        if (meterId.HasValue && meterId.Value != Guid.Empty)
        {
            var selectedMeter = allMeters.FirstOrDefault(m => m.Id == meterId.Value);
            if (selectedMeter is null)
            {
                return View("~/Views/Zone/ReportsAnalytics.cshtml", new ZoneReportsPageViewModel(
                    selectedFrom, selectedTo, meterId, meterOptions,
                    ValidationMessage: "Select a meter assigned to this zone."));
            }

            tableMeters = [selectedMeter];
            trendMeters = [selectedMeter];
            reportPage = 1;
            reportPageSize = 1;
            totalMeters = 1;
        }
        else if (!string.IsNullOrWhiteSpace(search))
        {
            var matchedMetersResult = await LoadAllZoneMetersAsync(zoneId, cancellationToken, search);
            if (!matchedMetersResult.Success || matchedMetersResult.Value is null)
            {
                return View("~/Views/Zone/ReportsAnalytics.cshtml", new ZoneReportsPageViewModel(
                    selectedFrom, selectedTo, meterId, meterOptions, Error: CreateError(
                        matchedMetersResult.Message ?? "Filtered meters could not be loaded.", "/zone/reports")));
            }

            trendMeters = matchedMetersResult.Value;
        }

        var fromUtc = new DateTimeOffset(selectedFrom.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var toUtc = new DateTimeOffset(selectedTo.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero).AddTicks(-1);
        var readingResults = await Task.WhenAll(trendMeters.Select(meter =>
            LoadMeterReadingsAsync(meter.Id, fromUtc, toUtc, cancellationToken)));

        var readingsByMeter = new Dictionary<Guid, IReadOnlyList<MeterReadingApiDto>>();
        for (var index = 0; index < trendMeters.Count; index++)
        {
            var readingResult = readingResults[index];
            if (!readingResult.Success || readingResult.Value is null)
            {
                return View("~/Views/Zone/ReportsAnalytics.cshtml", new ZoneReportsPageViewModel(
                    selectedFrom, selectedTo, meterId, meterOptions, Error: CreateError(
                        readingResult.Message ?? "Meter readings could not be loaded.", "/zone/reports")));
            }

            readingsByMeter[trendMeters[index].Id] = readingResult.Value;
        }

        var reportReadings = readingsByMeter.Values
            .SelectMany(readings => readings)
            .Where(reading => !IsHourlySnapshot(reading.Notes))
            .ToArray();

        var chartGroups = reportReadings
            .GroupBy(reading => DateOnly.FromDateTime(reading.ReadingTimestampUtc.UtcDateTime))
            .OrderBy(group => group.Key)
            .ToArray();
        var chart = chartGroups.Length == 0
            ? null
            : new ChartCardViewModel(
                "zone-report-consumption-trend",
                "Energy usage trend",
                ChartKind.Line,
                chartGroups.Select(group => group.Key.ToString("MMM d", CultureInfo.CurrentCulture)).ToArray(),
                [new("Consumption (kWh)", chartGroups.Select(group => (double)group.Sum(reading => reading.Consumption)).ToArray())],
                $"Daily consumption from {selectedFrom:yyyy-MM-dd} through {selectedTo:yyyy-MM-dd}.");

        var rows = tableMeters.Select(meter =>
        {
            readingsByMeter.TryGetValue(meter.Id, out var meterReadings);
            var dailyReadings = meterReadings?.Where(reading => !IsHourlySnapshot(reading.Notes)).ToArray() ?? [];
            var latestAt = dailyReadings.Length == 0
                ? "—"
                : dailyReadings.Max(reading => reading.ReadingTimestampUtc).ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.CurrentCulture);

            return new DataTableRowViewModel(meter.Id.ToString("D"), new Dictionary<string, string>
            {
                ["meterNumber"] = meter.MeterNumber,
                ["ownerName"] = meter.OwnerName,
                ["consumption"] = dailyReadings.Sum(reading => reading.Consumption).ToString("N2", CultureInfo.CurrentCulture),
                ["readingCount"] = dailyReadings.Length.ToString(CultureInfo.CurrentCulture),
                ["latestAt"] = latestAt
            });
        }).ToArray();

        var filters = new Dictionary<string, string>
        {
            ["fromDate"] = selectedFrom.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["toDate"] = selectedTo.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["meterId"] = meterId?.ToString("D") ?? string.Empty
        };
        var table = new DataTableViewModel(
            "/zone/reports",
            [
                new("meterNumber", "Meter ID"),
                new("ownerName", "Customer"),
                new("consumption", "Consumption (kWh)", Sortable: false),
                new("readingCount", "Daily readings", Sortable: false),
                new("latestAt", "Latest reading", Sortable: false)
            ],
            rows,
            new PaginationViewModel("/zone/reports", reportPage, reportPageSize, totalMeters,
                search, selectedSort, direction, filters),
            EmptyMessage: "No meter readings were found for this date range.");

        return View("~/Views/Zone/ReportsAnalytics.cshtml", new ZoneReportsPageViewModel(
            selectedFrom, selectedTo, meterId, meterOptions, chart, table));
    }

    [HttpGet("reports/generate")]
    public async Task<IActionResult> GenerateReport(CancellationToken cancellationToken = default)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var form = new GenerateZoneReportInput { FromDate = today.AddDays(-30), ToDate = today };
        var options = await LoadGenerateMeterOptionsAsync(cancellationToken);
        return View("~/Views/Zone/GenerateReport.cshtml", new GenerateZoneReportPageViewModel(form, options.Options, Error: options.Error));
    }

    [HttpPost("reports/generate")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> GenerateReport(
        [Bind(Prefix = "Form")] GenerateZoneReportInput form,
        CancellationToken cancellationToken = default)
    {
        var options = await LoadGenerateMeterOptionsAsync(cancellationToken);
        if (options.Error is not null)
        {
            return View("~/Views/Zone/GenerateReport.cshtml", new GenerateZoneReportPageViewModel(form, options.Options, Error: options.Error));
        }

        if (form.MeterId is Guid selectedMeterId &&
            options.Options.All(option => !string.Equals(option.Value, selectedMeterId.ToString("D"), StringComparison.OrdinalIgnoreCase)))
        {
            ModelState.AddModelError("Form.MeterId", "Select a meter assigned to this zone.");
        }

        if (!ModelState.IsValid)
        {
            return View("~/Views/Zone/GenerateReport.cshtml", new GenerateZoneReportPageViewModel(form, options.Options));
        }

        return View("~/Views/Zone/GenerateReport.cshtml", new GenerateZoneReportPageViewModel(
            form,
            options.Options,
            "Your report request is valid. Report generation and saving are not available in Phase 1."));
    }

    [HttpGet("alerts")]
    public async Task<IActionResult> Alerts(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = DefaultPageSize,
        [FromQuery] string? search = null,
        [FromQuery(Name = "filters[severity]")] string? severity = null,
        [FromQuery(Name = "filters[status]")] string? status = null,
        [FromQuery] string? sort = null,
        [FromQuery] string? dir = null,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetZoneId(out var zoneId))
        {
            return View("~/Views/Zone/Alerts.cshtml", new ZoneAlertsPageViewModel(
                Error: CreateError("Your assigned zone could not be identified. Please sign in again.", "/zone/alerts")));
        }

        severity = NormalizeAlertSeverity(severity);
        status = NormalizeAlertStatus(status);
        if (!string.IsNullOrWhiteSpace(Request.Query["filters[severity]"]) && severity is null ||
            !string.IsNullOrWhiteSpace(Request.Query["filters[status]"]) && status is null)
        {
            return View("~/Views/Zone/Alerts.cshtml", new ZoneAlertsPageViewModel(
                Error: CreateError("Choose a valid alert severity and status filter.", "/zone/alerts")));
        }

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, ApiPageSize);
        var direction = string.Equals(dir, "desc", StringComparison.OrdinalIgnoreCase) ? "desc" : "asc";
        var sortBy = NormalizeAlertSort(sort);
        var result = await _apiClient.GetAlertsAsync(zoneId,
            new ZoneAlertsQuery(page, pageSize, search, severity, status, sortBy, direction), cancellationToken);

        if (!result.Success || result.Value is null)
        {
            return View("~/Views/Zone/Alerts.cshtml", new ZoneAlertsPageViewModel(
                Error: CreateError(result.Message ?? "Zone alerts could not be loaded.", "/zone/alerts")));
        }

        var rows = result.Value.Items.Select(alert => new DataTableRowViewModel(
            alert.Id.ToString("D"),
            new Dictionary<string, string>
            {
                ["code"] = alert.Code,
                ["title"] = alert.Title,
                ["meterNumber"] = alert.MeterNumber ?? "—",
                ["severity"] = alert.Severity,
                ["status"] = alert.Status,
                ["createdAt"] = alert.CreatedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.CurrentCulture)
            },
            Badges: new Dictionary<string, StatusBadgeViewModel>
            {
                ["severity"] = new(ToSeverityBadge(alert.Severity), alert.Severity)
            })).ToArray();

        var filters = new Dictionary<string, string>
        {
            ["severity"] = severity ?? string.Empty,
            ["status"] = status ?? string.Empty
        };
        var table = new DataTableViewModel(
            "/zone/alerts",
            [
                new("code", "Alert ID"),
                new("title", "Alert"),
                new("meterNumber", "Meter", Sortable: false),
                new("severity", "Severity"),
                new("status", "Status"),
                new("createdAt", "Created", Sortable: false)
            ],
            rows,
            new PaginationViewModel("/zone/alerts", result.Value.Page, result.Value.PageSize,
                result.Value.TotalCount, search, sort, direction, filters),
            [
                new("severity", "Severity", severity, [new("", "All severities"), new("Critical", "Critical"), new("Warning", "Warning"), new("Info", "Info")]),
                new("status", "Status", status, [new("", "All statuses"), new("Pending", "Pending"), new("Acknowledged", "Acknowledged"), new("Resolved", "Resolved")])
            ],
            EmptyMessage: "No alerts match the selected filters.");

        return View("~/Views/Zone/Alerts.cshtml", new ZoneAlertsPageViewModel(table));
    }

    [HttpGet("settings")]
    public Task<IActionResult> Settings(CancellationToken cancellationToken = default) =>
        LoadZoneSettingsAsync(null, cancellationToken);

    [HttpPost("settings")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveSettings([Bind(Prefix = "Form")] ZoneSettingsInput form, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || !TryGetZoneId(out var zoneId))
            return await LoadZoneSettingsAsync(form, cancellationToken);

        var result = await _apiClient.UpdateZoneSettingsAsync(zoneId, form.ToRequest(), cancellationToken);
        if (!result.Success)
        {
            ModelState.AddSettingsErrors<ZoneSettingsInput, ZoneSettingsApiDto>(result);
            return await LoadZoneSettingsAsync(form, cancellationToken);
        }

        TempData["ZoneSettingsNotice"] = "Zone settings saved.";
        return RedirectToAction(nameof(Settings));
    }

    private async Task<IActionResult> LoadZoneSettingsAsync(ZoneSettingsInput? form, CancellationToken cancellationToken)
    {
        if (!TryGetZoneId(out var zoneId))
        {
            return View("~/Views/Zone/Settings.cshtml", new ZoneSettingsPageViewModel(
                Error: CreateError("Your assigned zone could not be identified. Please sign in again.", "/zone/settings")));
        }

        var result = await _apiClient.GetZoneSettingsAsync(zoneId, cancellationToken);
        if (result.Error && form is null)
        {
            return View("~/Views/Zone/Settings.cshtml", new ZoneSettingsPageViewModel(
                Error: CreateError(result.Message ?? "Zone settings could not be loaded.", "/zone/settings")));
        }

        var settings = result.Value;
        form ??= settings is null ? new ZoneSettingsInput() : ZoneSettingsInput.FromSaved(settings);
        return View("~/Views/Zone/Settings.cshtml", new ZoneSettingsPageViewModel(form, settings?.ZoneName));
    }

    private bool TryGetZoneId(out Guid zoneId)
    {
        if (Guid.TryParse(User.FindFirstValue("zoneId"), out zoneId) && zoneId != Guid.Empty) return true;
        _logger.LogError("Zone pages cannot load because the authenticated zone ID claim is missing or invalid.");
        zoneId = Guid.Empty;
        return false;
    }

    private async Task<(IReadOnlyList<SelectOptionViewModel> Options, ErrorStateViewModel? Error)> LoadGenerateMeterOptionsAsync(
        CancellationToken cancellationToken)
    {
        if (!TryGetZoneId(out var zoneId))
        {
            return ([], CreateError("Your assigned zone could not be identified. Please sign in again.", "/zone/reports/generate"));
        }

        var result = await LoadAllZoneMetersAsync(zoneId, cancellationToken);
        return result.Success && result.Value is not null
            ? (ToMeterOptions(result.Value), null)
            : ([], CreateError(result.Message ?? "Zone meters could not be loaded.", "/zone/reports/generate"));
    }

    private async Task<IReadOnlyList<SelectOptionViewModel>> LoadMeterOptionsAsync(
        Guid zoneId,
        CancellationToken cancellationToken)
    {
        var result = await LoadAllZoneMetersAsync(zoneId, cancellationToken);
        return result.Success && result.Value is not null ? ToMeterOptions(result.Value) : [];
    }

    private async Task<ApiResult<IReadOnlyList<MeterApiDto>>> LoadAllZoneMetersAsync(
        Guid zoneId,
        CancellationToken cancellationToken,
        string? search = null)
    {
        var first = await _apiClient.GetMetersAsync(zoneId, 1, ApiPageSize, search, "meterNumber", "asc", cancellationToken);
        if (!first.Success || first.Value is null)
        {
            return first.NotFound
                ? ApiResult<IReadOnlyList<MeterApiDto>>.FromNotFound(first.Message ?? "Zone meters were not found.")
                : ApiResult<IReadOnlyList<MeterApiDto>>.FromError(first.Message ?? "Zone meters could not be loaded.");
        }

        var meters = first.Value.Items.ToList();
        for (var currentPage = 2; currentPage <= first.Value.TotalPages; currentPage++)
        {
            var next = await _apiClient.GetMetersAsync(zoneId, currentPage, ApiPageSize, search, "meterNumber", "asc", cancellationToken);
            if (!next.Success || next.Value is null)
            {
                return next.NotFound
                    ? ApiResult<IReadOnlyList<MeterApiDto>>.FromNotFound(next.Message ?? "Zone meters were not found.")
                    : ApiResult<IReadOnlyList<MeterApiDto>>.FromError(next.Message ?? "Zone meters could not be loaded.");
            }

            meters.AddRange(next.Value.Items);
        }

        return ApiResult<IReadOnlyList<MeterApiDto>>.FromSuccess(meters);
    }

    private async Task<ApiResult<IReadOnlyList<MeterReadingApiDto>>> LoadMeterReadingsAsync(
        Guid meterId,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken cancellationToken)
    {
        var first = await _apiClient.GetMeterReadingsAsync(meterId, fromUtc, toUtc, 1, ApiPageSize, cancellationToken);
        if (!first.Success || first.Value is null)
        {
            return first.NotFound
                ? ApiResult<IReadOnlyList<MeterReadingApiDto>>.FromNotFound(first.Message ?? "Meter readings were not found.")
                : ApiResult<IReadOnlyList<MeterReadingApiDto>>.FromError(first.Message ?? "Meter readings could not be loaded.");
        }

        var readings = first.Value.Items.ToList();
        for (var currentPage = 2; currentPage <= first.Value.TotalPages; currentPage++)
        {
            var next = await _apiClient.GetMeterReadingsAsync(meterId, fromUtc, toUtc, currentPage, ApiPageSize, cancellationToken);
            if (!next.Success || next.Value is null)
            {
                return next.NotFound
                    ? ApiResult<IReadOnlyList<MeterReadingApiDto>>.FromNotFound(next.Message ?? "Meter readings were not found.")
                    : ApiResult<IReadOnlyList<MeterReadingApiDto>>.FromError(next.Message ?? "Meter readings could not be loaded.");
            }

            readings.AddRange(next.Value.Items);
        }

        return ApiResult<IReadOnlyList<MeterReadingApiDto>>.FromSuccess(readings);
    }

    private static IReadOnlyList<SelectOptionViewModel> ToMeterOptions(IEnumerable<MeterApiDto> meters) =>
        [new(string.Empty, "All meters"), .. meters.Select(meter =>
            new SelectOptionViewModel(meter.Id.ToString("D"), $"{meter.MeterNumber} — {meter.OwnerName}"))];

    private static ErrorStateViewModel CreateError(string message, string retryUrl) =>
        new(message, "Unable to load zone data", [new("Retry", retryUrl, "btn-outline-primary")]);

    private static bool IsHourlySnapshot(string? notes) =>
        string.Equals(notes, "Hourly interval snapshot", StringComparison.OrdinalIgnoreCase);

    private static string NormalizeReportSort(string? sort) => sort?.Trim().ToLowerInvariant() switch
    {
        "ownername" => "ownerName",
        _ => "meterNumber"
    };

    private static string NormalizeAlertSort(string? sort) => sort?.Trim().ToLowerInvariant() switch
    {
        "title" => "title",
        "severity" => "severity",
        "status" => "status",
        "createdat" or "createdatutc" => "createdAtUtc",
        _ => "code"
    };

    private static string? NormalizeAlertSeverity(string? severity) => severity?.Trim().ToLowerInvariant() switch
    {
        "critical" => "Critical",
        "warning" => "Warning",
        "info" => "Info",
        _ => null
    };

    private static string? NormalizeAlertStatus(string? status) => status?.Trim().ToLowerInvariant() switch
    {
        "pending" => "Pending",
        "acknowledged" => "Acknowledged",
        "resolved" => "Resolved",
        _ => null
    };

    private static StatusBadgeKind ToSeverityBadge(string severity) => severity.Trim().ToLowerInvariant() switch
    {
        "critical" => StatusBadgeKind.Critical,
        "warning" => StatusBadgeKind.Warning,
        _ => StatusBadgeKind.Info
    };
}
