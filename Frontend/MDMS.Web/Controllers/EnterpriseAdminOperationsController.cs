using System.Globalization;
using MDMS.Web.Models.Api;
using MDMS.Web.Configuration;
using MDMS.Web.Services.ApiClient;
using MDMS.Web.ViewModels.Enterprise;
using MDMS.Web.ViewModels.Shared;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.Web.Controllers;

public sealed partial class EnterpriseController
{
    private async Task<IActionResult> LoadEnterpriseReportsAsync(CancellationToken cancellationToken)
    {
        var requestedPeriod = Request.Query["period"].FirstOrDefault();
        var period = string.IsNullOrWhiteSpace(requestedPeriod)
            ? "Month"
            : NormalizeReportPeriod(requestedPeriod);
        if (period is null)
        {
            return View("~/Views/Enterprise/ReportsAnalytics.cshtml", new EnterpriseReportsPageViewModel(
                SelectedPeriod: "Month",
                Error: Error("Choose a valid reporting period.", "/enterprise/reports")));
        }

        var zonesTask = LoadAllZonesAsync(cancellationToken);
        var metersTask = LoadAllEnterpriseMetersAsync(cancellationToken);
        await Task.WhenAll(zonesTask, metersTask);
        var zonesResult = await zonesTask;
        var metersResult = await metersTask;
        if (!zonesResult.Success || zonesResult.Value is null || !metersResult.Success || metersResult.Value is null)
        {
            return View("~/Views/Enterprise/ReportsAnalytics.cshtml", new EnterpriseReportsPageViewModel(
                period,
                Error: Error(zonesResult.Message ?? metersResult.Message ?? "Enterprise consumption data could not be loaded.", $"/enterprise/reports?period={period}")));
        }

        var now = DateTimeOffset.UtcNow;
        var (currentStart, previousStart, previousEnd, currentLabel, previousLabel) = GetComparisonWindow(period, now);
        using var throttle = new SemaphoreSlim(8, 8);
        var meterReadingsTasks = metersResult.Value.Select(async meter =>
        {
            await throttle.WaitAsync(cancellationToken);
            try
            {
                var readings = await LoadAllMeterReadingsAsync(meter.Id, previousStart, now, cancellationToken);
                return (Meter: meter, Readings: readings);
            }
            finally
            {
                throttle.Release();
            }
        }).ToArray();

        var meterReadings = await Task.WhenAll(meterReadingsTasks);
        var failedReadings = meterReadings.FirstOrDefault(item => !item.Readings.Success || item.Readings.Value is null);
        if (failedReadings.Readings is not null && (!failedReadings.Readings.Success || failedReadings.Readings.Value is null))
        {
            return View("~/Views/Enterprise/ReportsAnalytics.cshtml", new EnterpriseReportsPageViewModel(
                period,
                Error: Error(failedReadings.Readings.Message ?? "Meter consumption data could not be loaded.", $"/enterprise/reports?period={period}")));
        }

        var totals = zonesResult.Value.ToDictionary(zone => zone.Id, _ => new ZoneConsumptionTotals());
        var hasReadings = false;
        foreach (var item in meterReadings)
        {
            if (item.Readings.Value is null || !totals.TryGetValue(item.Meter.ZoneId, out var total)) continue;
            foreach (var reading in item.Readings.Value)
            {
                if (IsHourlySnapshot(reading.Notes)) continue;
                hasReadings = true;
                if (reading.ReadingTimestampUtc >= currentStart)
                {
                    total.Current += reading.Consumption;
                }
                else if (reading.ReadingTimestampUtc >= previousStart && reading.ReadingTimestampUtc <= previousEnd)
                {
                    total.Previous += reading.Consumption;
                }
            }
        }

        var chart = !hasReadings || zonesResult.Value.Count == 0
            ? null
            : new ChartCardViewModel(
                "enterprise-consumption-by-zone-report",
                "Consumption by zone",
                ChartKind.GroupedBar,
                zonesResult.Value.Select(zone => $"{zone.Code} — {zone.Name}").ToArray(),
                [
                    new(_localizer["{0} to date (kWh)", _localizer[currentLabel].Value].Value, zonesResult.Value.Select(zone => (double)totals[zone.Id].Current).ToArray()),
                    new(_localizer["{0} to date (kWh)", _localizer[previousLabel].Value].Value, zonesResult.Value.Select(zone => (double)totals[zone.Id].Previous).ToArray())
                ],
                "Compares each zone with the same elapsed portion of the previous period.");

        return View("~/Views/Enterprise/ReportsAnalytics.cshtml", new EnterpriseReportsPageViewModel(period, chart));
    }

    private async Task<IActionResult> LoadEnterpriseAlertsAsync(CancellationToken cancellationToken)
    {
        var page = Math.Max(1, ReadIntQuery("page", 1));
        var pageSize = Math.Clamp(ReadIntQuery("pageSize", 10), 1, EnterprisePageSizeLimit);
        var search = Request.Query["search"].FirstOrDefault();
        var zoneValue = Request.Query["filters[zoneId]"].FirstOrDefault();
        var severity = NormalizeAlertSeverity(Request.Query["filters[severity]"].FirstOrDefault());
        var status = NormalizeAlertStatus(Request.Query["filters[status]"].FirstOrDefault());
        var zoneId = ParseOptionalId(zoneValue);
        if ((!string.IsNullOrWhiteSpace(zoneValue) && zoneId is null) ||
            (!string.IsNullOrWhiteSpace(Request.Query["filters[severity]"]) && severity is null) ||
            (!string.IsNullOrWhiteSpace(Request.Query["filters[status]"]) && status is null))
        {
            return View("~/Views/Enterprise/Alerts.cshtml", new EnterpriseAlertsPageViewModel(
                Error: Error("Choose valid zone, severity, and status filters.", "/enterprise/alerts")));
        }

        var sort = NormalizeAlertSort(Request.Query["sort"].FirstOrDefault());
        var direction = NormalizeDirection(Request.Query["dir"].FirstOrDefault());
        var zonesTask = LoadAllZonesAsync(cancellationToken);
        var alertsTask = _zoneOperationsApiClient.GetAlertsAsync(zoneId,
            new ZoneAlertsQuery(page, pageSize, search, severity, status, sort, direction), cancellationToken);
        await Task.WhenAll(zonesTask, alertsTask);
        var zonesResult = await zonesTask;
        var alertsResult = await alertsTask;
        if (!zonesResult.Success || zonesResult.Value is null || !alertsResult.Success || alertsResult.Value is null)
        {
            var message = zonesResult.Message ?? alertsResult.Message ?? "Enterprise alerts could not be loaded.";
            return View("~/Views/Enterprise/Alerts.cshtml", new EnterpriseAlertsPageViewModel(
                Error: Error(message, Request.Path + Request.QueryString)));
        }

        var rows = alertsResult.Value.Items.Select(alert => new DataTableRowViewModel(
            alert.Id.ToString("D"),
            new Dictionary<string, string>
            {
                ["code"] = alert.Code,
                ["title"] = alert.Title,
                ["zone"] = alert.ZoneName,
                ["meter"] = alert.MeterNumber ?? "—",
                ["severity"] = alert.Severity,
                ["status"] = alert.Status,
                ["createdAt"] = alert.CreatedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.CurrentCulture)
            },
            Badges: new Dictionary<string, StatusBadgeViewModel>
            {
                ["severity"] = SeverityBadge(alert.Severity)
            })).ToArray();
        var filters = new Dictionary<string, string>
        {
            ["zoneId"] = zoneId?.ToString("D") ?? string.Empty,
            ["severity"] = severity ?? string.Empty,
            ["status"] = status ?? string.Empty
        };
        var zoneOptions = new List<FilterOptionViewModel> { new(string.Empty, "All zones") };
        zoneOptions.AddRange(zonesResult.Value.Select(zone => new FilterOptionViewModel(
            zone.Id.ToString("D"), $"{zone.Code} — {zone.Name}")));
        var table = new DataTableViewModel(
            "/enterprise/alerts",
            [
                new("code", "Alert ID"), new("title", "Alert"), new("zone", "Zone", Sortable: false),
                new("meter", "Meter", Sortable: false), new("severity", "Severity"), new("status", "Status"),
                new("createdAt", "Created", Sortable: false)
            ],
            rows,
            new PaginationViewModel("/enterprise/alerts", alertsResult.Value.Page, alertsResult.Value.PageSize,
                alertsResult.Value.TotalCount, search, sort, direction, filters),
            [
                new("zoneId", "Zone", zoneId?.ToString("D"), zoneOptions),
                new("severity", "Severity", severity,
                    [new("", "All severities"), new("Critical", "Critical"), new("Warning", "Warning"), new("Info", "Info")]),
                new("status", "Status", status,
                    [new("", "All statuses"), new("Pending", "Pending"), new("Acknowledged", "Acknowledged"), new("Resolved", "Resolved")])
            ],
            EmptyMessage: "No alerts match the selected filters.");

        return View("~/Views/Enterprise/Alerts.cshtml", new EnterpriseAlertsPageViewModel(table));
    }

    private async Task<IActionResult> LoadEnterpriseAuditLogsAsync(CancellationToken cancellationToken, string? exportFormat = null)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var fromValue = Request.Query["filters[fromDate]"].FirstOrDefault();
        var toValue = Request.Query["filters[toDate]"].FirstOrDefault();
        var selectedFrom = ParseDate(fromValue) ?? today.AddDays(-30);
        var selectedTo = ParseDate(toValue) ?? today;
        var userValue = Request.Query["filters[userId]"].FirstOrDefault();
        var selectedUserId = ParseOptionalId(userValue);
        var selectedStatus = NormalizeAuditStatus(Request.Query["filters[status]"].FirstOrDefault());
        var search = Request.Query["search"].FirstOrDefault();
        var sort = NormalizeAuditSort(Request.Query["sort"].FirstOrDefault());
        var direction = NormalizeDirection(Request.Query["dir"].FirstOrDefault());
        var retryUrl = Request.Path + Request.QueryString;

        IActionResult ShowValidation(string message) =>
            View("~/Views/Enterprise/AuditLogs.cshtml", new EnterpriseAuditLogsPageViewModel(
                FromDate: selectedFrom, ToDate: selectedTo, SelectedUserId: selectedUserId,
                SelectedStatus: selectedStatus, ValidationMessage: message, Search: search,
                Sort: sort, SortDirection: direction));

        string? validationMessage = null;
        if ((!string.IsNullOrWhiteSpace(fromValue) && ParseDate(fromValue) is null) ||
            (!string.IsNullOrWhiteSpace(toValue) && ParseDate(toValue) is null))
        {
            validationMessage = "Enter valid start and end dates.";
        }
        else if (selectedFrom > selectedTo)
        {
            validationMessage = "Start date must be on or before the end date.";
        }
        else if (!string.IsNullOrWhiteSpace(userValue) && selectedUserId is null)
        {
            validationMessage = "Choose a valid user filter.";
        }
        else if (!string.IsNullOrWhiteSpace(Request.Query["filters[status]"]) && selectedStatus is null)
        {
            validationMessage = "Choose a valid audit status.";
        }

        if (validationMessage is not null)
            return ShowValidation(validationMessage);

        var fromUtc = new DateTimeOffset(selectedFrom.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var toUtc = new DateTimeOffset(selectedTo.ToDateTime(TimeOnly.MaxValue), TimeSpan.Zero);
        if (exportFormat is not null)
        {
            var format = exportFormat.Trim().ToLowerInvariant();
            if (format is not ("csv" or "pdf")) return ShowValidation("Choose CSV or PDF.");

            var export = await _enterpriseApiClient.DownloadAuditLogsAsync(
                format, selectedUserId, selectedStatus, fromUtc, toUtc, search, sort, direction, cancellationToken);
            if (export.Problem?.Status == StatusCodes.Status401Unauthorized) return Challenge();
            if (export.Problem?.Status == StatusCodes.Status403Forbidden) return Forbid();
            if (export.Value is not { } download)
                return ShowValidation(export.Message ?? "The audit export could not be downloaded.");

            Response.RegisterForDispose(download);
            return File(download.Content, download.ContentType, download.FileName);
        }

        var page = Math.Max(1, ReadIntQuery("page", 1));
        var pageSize = Math.Clamp(ReadIntQuery("pageSize", 15), 1, EnterprisePageSizeLimit);
        var usersTask = LoadAllUsersAsync(null, cancellationToken);
        var logsTask = _enterpriseApiClient.GetAuditLogsAsync(selectedUserId, selectedStatus, fromUtc, toUtc,
            page, pageSize, search, sort, direction, cancellationToken);
        await Task.WhenAll(usersTask, logsTask);
        var usersResult = await usersTask;
        var logsResult = await logsTask;
        if (!usersResult.Success || usersResult.Value is null || !logsResult.Success || logsResult.Value is null)
        {
            var message = usersResult.Message ?? logsResult.Message ?? "Audit logs could not be loaded.";
            return View("~/Views/Enterprise/AuditLogs.cshtml", new EnterpriseAuditLogsPageViewModel(
                FromDate: selectedFrom, ToDate: selectedTo, SelectedUserId: selectedUserId,
                SelectedStatus: selectedStatus,
                Error: Error(message, string.IsNullOrWhiteSpace(retryUrl) ? "/enterprise/audit-logs" : retryUrl)));
        }

        var rows = logsResult.Value.Items.Select(log => new DataTableRowViewModel(
            log.Id.ToString("D"),
            new Dictionary<string, string>
            {
                ["code"] = log.Code,
                ["timestamp"] = log.TimestampUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.CurrentCulture),
                ["user"] = log.UserName,
                ["action"] = log.Action,
                ["resource"] = HideTrailingGuid(log.Resource),
                ["status"] = log.Status
            },
            Badges: new Dictionary<string, StatusBadgeViewModel>
            {
                ["status"] = new(string.Equals(log.Status, "Success", StringComparison.OrdinalIgnoreCase)
                    ? StatusBadgeKind.Active
                    : StatusBadgeKind.Critical, log.Status)
            })).ToArray();
        var filters = new Dictionary<string, string>
        {
            ["userId"] = selectedUserId?.ToString("D") ?? string.Empty,
            ["status"] = selectedStatus ?? string.Empty,
            ["fromDate"] = selectedFrom.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["toDate"] = selectedTo.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
        };
        var table = new DataTableViewModel(
            "/enterprise/audit-logs",
            [new("code", "Log ID"), new("timestamp", "Timestamp"), new("user", "User"),
             new("action", "Action"), new("resource", "Resource"), new("status", "Status")],
            rows,
            new PaginationViewModel("/enterprise/audit-logs", logsResult.Value.Page, logsResult.Value.PageSize,
                logsResult.Value.TotalCount, search, sort, direction, filters),
            EmptyMessage: "No audit logs match the selected filters.",
            EnableSearch: false);
        var userOptions = new List<SelectOptionViewModel> { new(string.Empty, "All users") };
        userOptions.AddRange(usersResult.Value
            .OrderBy(user => user.Name, StringComparer.OrdinalIgnoreCase)
            .Select(user => new SelectOptionViewModel(user.Id.ToString("D"), $"{user.Name} ({user.Code})")));

        return View("~/Views/Enterprise/AuditLogs.cshtml", new EnterpriseAuditLogsPageViewModel(
            table, userOptions, selectedFrom, selectedTo, selectedUserId, selectedStatus));
    }

    private static string HideTrailingGuid(string value)
    {
        if (string.IsNullOrEmpty(value)) return value;
        var separator = value.LastIndexOf(" (", StringComparison.Ordinal);
        if (separator < 0 || value[^1] != ')') return value;

        var candidate = value.AsSpan(separator + 2, value.Length - separator - 3);
        return Guid.TryParse(candidate, out _) ? value[..separator] : value;
    }

    private async Task<IActionResult> LoadEnterpriseSettingsAsync(CancellationToken cancellationToken)
    {
        var result = await _enterpriseApiClient.GetEnterpriseSettingsAsync(cancellationToken);
        if (!result.Success || result.Value is null)
        {
            return View("~/Views/Enterprise/Settings.cshtml", new EnterpriseSettingsPageViewModel(
                Error: Error(result.Message ?? "Enterprise settings could not be loaded.", "/enterprise/settings")));
        }

        var form = result.Value is { } settings ? EnterpriseSettingsInput.FromSaved(settings) : new EnterpriseSettingsInput();
        return View("~/Views/Enterprise/Settings.cshtml", new EnterpriseSettingsPageViewModel(form));
    }

    private async Task<IActionResult> SaveEnterpriseSettingsAsync(EnterpriseSettingsInput form, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return View("~/Views/Enterprise/Settings.cshtml", new EnterpriseSettingsPageViewModel(form));

        var result = await _enterpriseApiClient.UpdateEnterpriseSettingsAsync(form.ToRequest(), cancellationToken);
        if (!result.Success)
        {
            ModelState.AddSettingsErrors<EnterpriseSettingsInput, EnterpriseSettingsApiDto>(result);
            return View("~/Views/Enterprise/Settings.cshtml", new EnterpriseSettingsPageViewModel(form));
        }

        _memoryCache.Remove(AppCacheKeys.EnterpriseAutoLogoutMinutes);
        TempData["EnterpriseSettingsNotice"] = _localizer["Enterprise settings saved."].Value;
        return RedirectToAction(nameof(Settings));
    }

    private async Task<ApiResult<IReadOnlyList<MeterApiDto>>> LoadAllEnterpriseMetersAsync(CancellationToken cancellationToken)
    {
        var first = await _enterpriseApiClient.GetMetersAsync(1, EnterprisePageSizeLimit, null, null, null,
            "meterNumber", "asc", cancellationToken);
        if (!first.Success || first.Value is null)
        {
            return ApiResult<IReadOnlyList<MeterApiDto>>.FromError(first.Message ?? "Enterprise meters could not be loaded.");
        }

        var meters = first.Value.Items.ToList();
        for (var page = 2; page <= first.Value.TotalPages; page++)
        {
            var next = await _enterpriseApiClient.GetMetersAsync(page, EnterprisePageSizeLimit, null, null, null,
                "meterNumber", "asc", cancellationToken);
            if (!next.Success || next.Value is null)
            {
                return ApiResult<IReadOnlyList<MeterApiDto>>.FromError(next.Message ?? "Enterprise meters could not be loaded.");
            }
            meters.AddRange(next.Value.Items);
        }

        return ApiResult<IReadOnlyList<MeterApiDto>>.FromSuccess(meters);
    }

    private async Task<ApiResult<IReadOnlyList<MeterReadingApiDto>>> LoadAllMeterReadingsAsync(
        Guid meterId, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken cancellationToken)
    {
        var first = await _zoneOperationsApiClient.GetMeterReadingsAsync(
            meterId, fromUtc, toUtc, 1, EnterprisePageSizeLimit, cancellationToken);
        if (!first.Success || first.Value is null)
        {
            return ApiResult<IReadOnlyList<MeterReadingApiDto>>.FromError(first.Message ?? "Meter readings could not be loaded.");
        }

        var readings = first.Value.Items.ToList();
        for (var page = 2; page <= first.Value.TotalPages; page++)
        {
            var next = await _zoneOperationsApiClient.GetMeterReadingsAsync(
                meterId, fromUtc, toUtc, page, EnterprisePageSizeLimit, cancellationToken);
            if (!next.Success || next.Value is null)
            {
                return ApiResult<IReadOnlyList<MeterReadingApiDto>>.FromError(next.Message ?? "Meter readings could not be loaded.");
            }
            readings.AddRange(next.Value.Items);
        }

        return ApiResult<IReadOnlyList<MeterReadingApiDto>>.FromSuccess(readings);
    }

    private static (DateTimeOffset CurrentStart, DateTimeOffset PreviousStart, DateTimeOffset PreviousEnd,
        string CurrentLabel, string PreviousLabel) GetComparisonWindow(string period, DateTimeOffset now)
    {
        if (period == "Year")
        {
            var currentStart = new DateTimeOffset(now.Year, 1, 1, 0, 0, 0, TimeSpan.Zero);
            var previousStart = currentStart.AddYears(-1);
            var previousDay = Math.Min(now.Day, DateTime.DaysInMonth(now.Year - 1, now.Month));
            var previousEnd = new DateTimeOffset(now.Year - 1, now.Month, previousDay,
                now.Hour, now.Minute, now.Second, TimeSpan.Zero).AddTicks(now.Ticks % TimeSpan.TicksPerSecond);
            return (currentStart, previousStart, previousEnd, "This year", "Previous year");
        }

        var monthStart = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);
        var lastMonthStart = monthStart.AddMonths(-1);
        var lastMonthDay = Math.Min(now.Day, DateTime.DaysInMonth(lastMonthStart.Year, lastMonthStart.Month));
        var lastMonthEnd = lastMonthStart.AddDays(lastMonthDay - 1).Add(now.TimeOfDay);
        return (monthStart, lastMonthStart, lastMonthEnd, "This month", "Previous month");
    }

    private static bool IsHourlySnapshot(string? notes) =>
        string.Equals(notes, "Hourly interval snapshot", StringComparison.OrdinalIgnoreCase);

    private static string? NormalizeReportPeriod(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "month" => "Month",
        "year" => "Year",
        _ => null
    };

    private static string? NormalizeAlertSeverity(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "critical" => "Critical",
        "warning" => "Warning",
        "info" => "Info",
        _ => null
    };

    private static string? NormalizeAlertStatus(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "pending" => "Pending",
        "acknowledged" => "Acknowledged",
        "resolved" => "Resolved",
        _ => null
    };

    private static string? NormalizeAuditStatus(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "success" => "Success",
        "failed" => "Failed",
        _ => null
    };

    private static string NormalizeAlertSort(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "code" => "code",
        "title" => "title",
        "severity" => "severity",
        "status" => "status",
        "zonename" => "zoneName",
        _ => "createdAtUtc"
    };

    private static string NormalizeAuditSort(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "code" => "code",
        "user" or "username" => "userName",
        "action" => "action",
        "resource" => "resource",
        "status" => "status",
        _ => "timestampUtc"
    };

    private sealed class ZoneConsumptionTotals
    {
        public decimal Current { get; set; }
        public decimal Previous { get; set; }
    }
}
