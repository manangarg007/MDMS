using System.Globalization;
using MDMS.Web.Models.Api;
using MDMS.Web.Services.ApiClient;
using MDMS.Web.ViewModels.Enterprise;
using MDMS.Web.ViewModels.Shared;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.Web.Controllers;

public sealed partial class EnterpriseController
{
    private const int EnterprisePageSizeLimit = 100;

    private async Task<IActionResult> LoadDashboardAsync(int? year, CancellationToken cancellationToken)
    {
        var selectedYear = year ?? DateTime.UtcNow.Year;
        if (selectedYear is < 2000 or > 2200)
        {
            selectedYear = DateTime.UtcNow.Year;
        }

        var dashboardTask = _dashboardApiClient.GetEnterpriseDashboardAsync(selectedYear, cancellationToken);
        var markerTask = _zonesApiClient.GetMarkersAsync(cancellationToken);
        await Task.WhenAll(dashboardTask, markerTask);
        var result = await dashboardTask;
        if (!result.Success || result.Value is null)
        {
            return View("~/Views/Enterprise/Dashboard.cshtml", new EnterpriseDashboardPageViewModel(
                Error: Error(result.Message ?? "Enterprise dashboard data could not be loaded.", $"/enterprise/dashboard?year={selectedYear}")));
        }

        var dashboard = result.Value;
        var chart = dashboard.ZoneConsumption.Count == 0
            ? null
            : new ChartCardViewModel(
                "enterprise-zone-consumption",
                "Average consumption by zone",
                ChartKind.Bar,
                dashboard.ZoneConsumption.Select(item => item.ZoneCode).ToArray(),
                [new("Average consumption (kWh)", dashboard.ZoneConsumption.Select(item => (double)item.AverageConsumptionKwh).ToArray())],
                "Average monthly consumption across meters in each zone.");
        var alerts = dashboard.RecentCriticalAlerts.Select(alert => new DataTableRowViewModel(
            alert.Id.ToString("D"),
            new Dictionary<string, string>
            {
                ["code"] = alert.Code,
                ["title"] = alert.Title,
                ["zone"] = alert.ZoneName,
                ["meter"] = alert.MeterNumber ?? "—",
                ["createdAt"] = alert.CreatedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.CurrentCulture),
                ["status"] = alert.Status
            },
            [new("View alerts", $"/enterprise/alerts?filters[zoneId]={alert.ZoneId:D}", "btn btn-sm btn-outline-primary")],
            new Dictionary<string, StatusBadgeViewModel> { ["status"] = new(StatusBadgeKind.Critical, alert.Severity) })).ToArray();

        var markerResult = await markerTask;
        return View("~/Views/Enterprise/Dashboard.cshtml", new EnterpriseDashboardPageViewModel(
            dashboard, chart, alerts,
            ZoneMarkers: markerResult.Success ? markerResult.Value : [],
            ZoneMarkerError: markerResult.Success ? null : markerResult.Message,
            GoogleMapsApiKey: (_configuration.GetValue<bool?>("GoogleMaps:Enabled") ?? true)
                ? _configuration["GoogleMaps:ApiKey"]
                : null,
            GoogleMapsEnabled: _configuration.GetValue<bool?>("GoogleMaps:Enabled") ?? true));
    }

    private async Task<IActionResult> LoadZoneDetailsAsync(Guid id, string? tab, CancellationToken cancellationToken)
    {
        if (id == Guid.Empty)
        {
            return NotFound();
        }

        var result = await _zonesApiClient.GetZoneAsync(id, cancellationToken);
        if (!result.Success || result.Value is null)
        {
            return View("~/Views/Enterprise/ZoneDetails.cshtml", new ZoneDetailsPageViewModel(
                Error: Error(result.Message ?? "Zone details could not be loaded.", $"/enterprise/zones/{id:D}")));
        }

        var zone = result.Value;
        var selectedTab = string.Equals(tab, "users", StringComparison.OrdinalIgnoreCase);
        var meterRows = zone.Meters.Select(meter => new DataTableRowViewModel(
            meter.Id.ToString("D"),
            new Dictionary<string, string>
            {
                ["meterNumber"] = meter.MeterNumber,
                ["owner"] = meter.OwnerName,
                ["status"] = meter.Status,
                ["lastReading"] = meter.LastReading.ToString("N2", CultureInfo.CurrentCulture),
                ["tariff"] = meter.TariffCategory
            },
            Badges: new Dictionary<string, StatusBadgeViewModel> { ["status"] = MeterBadge(meter.Status) })).ToArray();
        var userRows = zone.Customers.Select(user => new DataTableRowViewModel(
            user.Id.ToString("D"),
            new Dictionary<string, string>
            {
                ["code"] = user.Code,
                ["name"] = user.Name,
                ["email"] = user.Email,
                ["status"] = user.Status,
                ["meterCount"] = user.MeterCount.ToString(CultureInfo.CurrentCulture)
            },
            Badges: new Dictionary<string, StatusBadgeViewModel> { ["status"] = UserBadge(user.Status) })).ToArray();

        return View("~/Views/Enterprise/ZoneDetails.cshtml", new ZoneDetailsPageViewModel(
            zone,
            BuildEmbeddedTable(
                [new("meterNumber", "Meter ID", Sortable: false), new("owner", "Customer", Sortable: false), new("status", "Status", Sortable: false),
                 new("lastReading", "Last reading", Sortable: false), new("tariff", "Tariff", Sortable: false)],
                meterRows, "No meters are assigned to this zone."),
            BuildEmbeddedTable(
                [new("code", "ID", Sortable: false), new("name", "Name", Sortable: false), new("email", "Email", Sortable: false),
                 new("status", "Status", Sortable: false), new("meterCount", "Meters", Sortable: false)],
                userRows, "No consumers are assigned to this zone."),
            selectedTab));
    }

    private async Task<IActionResult> LoadZoneFormAsync(
        ZoneFormInput form, Guid? id, CancellationToken cancellationToken)
    {
        if (id is null)
            return View("~/Views/Enterprise/ZoneForm.cshtml", new ZoneFormPageViewModel(
                form, [], "Add Zone", "/enterprise/zones/add", IsCreate: true));

        var actionUrl = $"/enterprise/zones/{id.Value:D}/edit";
        var admins = await LoadAllUsersAsync("ZoneAdmin", cancellationToken);
        if (!admins.Success || admins.Value is null)
        {
            return View("~/Views/Enterprise/ZoneForm.cshtml", new ZoneFormPageViewModel(
                form, [], "Edit Zone", actionUrl,
                Error: Error(admins.Message ?? "Zone administrators could not be loaded.", actionUrl)));
        }

        return View("~/Views/Enterprise/ZoneForm.cshtml", new ZoneFormPageViewModel(
            form, ToUserOptions(admins.Value), "Edit Zone", actionUrl));
    }

    private async Task<IActionResult> SubmitZoneFormAsync(
        Guid? id, ZoneFormInput form, CancellationToken cancellationToken)
    {
        if (id is null)
        {
            if (string.IsNullOrWhiteSpace(form.AdminName))
                ModelState.AddModelError("Form.AdminName", _localizer["Enter the zone administrator's name."]);
            if (string.IsNullOrWhiteSpace(form.AdminEmail))
                ModelState.AddModelError("Form.AdminEmail", _localizer["Enter the zone administrator's email."]);
        }

        if (!ModelState.IsValid)
            return await LoadZoneFormAsync(form, id, cancellationToken);

        var result = id is Guid zoneId
            ? await _zonesApiClient.UpdateZoneAsync(zoneId, new(form.Name, form.Location, form.Pincode,
                form.Description, form.Latitude, form.Longitude, form.AdminId, form.ConcurrencyToken), cancellationToken)
            : await _zonesApiClient.CreateZoneAsync(new(form.Name, form.Location, form.Pincode,
                form.Description, form.Latitude, form.Longitude, form.AdminName, form.AdminEmail, form.AdminPhone),
                cancellationToken);

        if (!result.Success)
        {
            AddZoneFormErrors(result, isCreate: id is null);
            return await LoadZoneFormAsync(form, id, cancellationToken);
        }

        TempData["ZoneNotice"] = id is null
            ? "Zone and administrator created."
            : "Zone updated.";
        return RedirectToAction(nameof(Zones));
    }

    private void AddZoneFormErrors(ApiResult<ZoneDto> result, bool isCreate)
    {
        if (result.Problem is not ValidationProblemDetails { Errors.Count: > 0 } problem)
        {
            ModelState.AddModelError(string.Empty, result.Message ?? "The zone could not be saved.");
            return;
        }

        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["name"] = "Form.Name",
            ["location"] = "Form.Location",
            ["pincode"] = "Form.Pincode",
            ["description"] = "Form.Description",
            ["latitude"] = "Form.Latitude",
            ["longitude"] = "Form.Longitude"
        };

        if (isCreate)
        {
            fields["adminName"] = "Form.AdminName";
            fields["adminEmail"] = "Form.AdminEmail";
            fields["adminPhone"] = "Form.AdminPhone";
            fields["email"] = "Form.AdminEmail";
            fields["phone"] = "Form.AdminPhone";
        }
        else
        {
            fields["adminId"] = "Form.AdminId";
        }

        foreach (var (field, errors) in problem.Errors)
        {
            var key = fields.GetValueOrDefault(field, string.Empty);
            foreach (var error in errors)
                ModelState.AddModelError(key, error);
        }
    }

    private async Task<IActionResult> LoadZoneEditFormAsync(Guid id, CancellationToken cancellationToken)
    {
        var zoneResult = await _zonesApiClient.GetZoneAsync(id, cancellationToken);
        if (!zoneResult.Success || zoneResult.Value is null)
        {
            var actionUrl = $"/enterprise/zones/{id:D}/edit";
            return View("~/Views/Enterprise/ZoneForm.cshtml", new ZoneFormPageViewModel(
                new ZoneFormInput(), [], "Edit Zone", actionUrl,
                Error: Error(zoneResult.Message ?? "Zone could not be loaded.", actionUrl)));
        }

        var zone = zoneResult.Value;
        return await LoadZoneFormAsync(new ZoneFormInput
        {
            Name = zone.Name,
            AdminId = zone.AdminId,
            Location = zone.Location,
            Pincode = zone.Pincode,
            Description = zone.Description,
            Latitude = zone.Latitude,
            Longitude = zone.Longitude,
            ConcurrencyToken = zone.ConcurrencyToken
        }, id, cancellationToken);
    }

    private async Task<IActionResult> LoadZoneStatusAsync(
        Guid id, string? status, string? message, CancellationToken cancellationToken)
    {
        if (status is not ("Active" or "Deactivated"))
            return BadRequest();

        var impactTask = _zonesApiClient.GetDeactivationImpactAsync(id, cancellationToken);
        var zoneTask = _zonesApiClient.GetZoneAsync(id, cancellationToken);
        await Task.WhenAll(impactTask, zoneTask);
        var impact = await impactTask;
        var zone = await zoneTask;
        return View("~/Views/Enterprise/ZoneStatus.cshtml", new ZoneStatusPageViewModel(
            id, status, impact.Value,
            impact.Success ? message : impact.Message ?? "The meter count could not be loaded.",
            zone.Value?.ConcurrencyToken ?? Guid.Empty));
    }

    private async Task<IActionResult> LoadEnterpriseMetersAsync(CancellationToken cancellationToken)
    {
        var page = Math.Max(1, ReadIntQuery("page", 1));
        var pageSize = Math.Clamp(ReadIntQuery("pageSize", 10), 1, EnterprisePageSizeLimit);
        var search = Request.Query["search"].FirstOrDefault();
        var zoneFilter = Request.Query["filters[zoneId]"].FirstOrDefault();
        var status = NormalizeMeterStatus(Request.Query["filters[status]"].FirstOrDefault());
        var zoneId = ParseOptionalId(zoneFilter);
        if (!string.IsNullOrWhiteSpace(zoneFilter) && zoneId is null ||
            !string.IsNullOrWhiteSpace(Request.Query["filters[status]"]) && status is null)
        {
            return View("~/Views/Enterprise/MeterManagement.cshtml", new EnterpriseMetersPageViewModel(
                Error: Error("Select a valid zone and meter status filter.", "/enterprise/meters")));
        }

        var sort = NormalizeMeterSort(Request.Query["sort"].FirstOrDefault());
        var direction = NormalizeDirection(Request.Query["dir"].FirstOrDefault());
        var meterTask = _enterpriseApiClient.GetMetersAsync(page, pageSize, search, zoneId, status, sort, direction, cancellationToken);
        var zoneTask = LoadAllZonesAsync(cancellationToken);
        var dashboardTask = _dashboardApiClient.GetEnterpriseDashboardAsync(null, cancellationToken);
        await Task.WhenAll(meterTask, zoneTask, dashboardTask);
        var meterResult = await meterTask;
        var zoneResult = await zoneTask;
        var dashboardResult = await dashboardTask;
        if (!meterResult.Success || meterResult.Value is null || !zoneResult.Success || zoneResult.Value is null ||
            !dashboardResult.Success || dashboardResult.Value is null)
        {
            var message = meterResult.Message ?? zoneResult.Message ?? dashboardResult.Message ?? "Enterprise meter data could not be loaded.";
            return View("~/Views/Enterprise/MeterManagement.cshtml", new EnterpriseMetersPageViewModel(
                Error: Error(message, "/enterprise/meters")));
        }

        var meters = meterResult.Value;
        var zoneOptions = new List<FilterOptionViewModel> { new(string.Empty, "All zones") };
        zoneOptions.AddRange(zoneResult.Value.Select(zone => new FilterOptionViewModel(zone.Id.ToString("D"), $"{zone.Code} — {zone.Name}")));
        var statusOptions = new[]
        {
            new FilterOptionViewModel(string.Empty, "All statuses"),
            new FilterOptionViewModel("Active", "Active"),
            new FilterOptionViewModel("Deactivated", "Deactivated"),
            new FilterOptionViewModel("Maintenance", "Maintenance")
        };
        var rows = meters.Items.Select(meter => new DataTableRowViewModel(
            meter.Id.ToString("D"),
            new Dictionary<string, string>
            {
                ["meterNumber"] = meter.MeterNumber,
                ["owner"] = meter.OwnerName,
                ["zone"] = $"{meter.ZoneName} ({meter.ZoneId:D})",
                ["status"] = meter.Status,
                ["lastReading"] = meter.LastReading.ToString("N2", CultureInfo.CurrentCulture),
                ["installed"] = meter.InstalledDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            },
            Actions: ManagementActions($"{MeterListUrl}/{meter.Id:D}", meter.Status),
            Badges: new Dictionary<string, StatusBadgeViewModel> { ["status"] = MeterBadge(meter.Status) })).ToArray();
        var filters = new Dictionary<string, string>
        {
            ["zoneId"] = zoneId?.ToString("D") ?? string.Empty,
            ["status"] = status ?? string.Empty
        };
        var table = new DataTableViewModel(
            "/enterprise/meters",
            [new("meterNumber", "Meter ID"), new("owner", "Customer"), new("zone", "Zone", Sortable: false),
             new("status", "Status"), new("lastReading", "Last reading"), new("installed", "Installed", Sortable: false)],
            rows,
            new PaginationViewModel("/enterprise/meters", meters.Page, meters.PageSize, meters.TotalCount, search, sort, direction, filters),
            [new("zoneId", "Zone", zoneId?.ToString("D"), zoneOptions), new("status", "Status", status, statusOptions)]);

        var summaries = dashboardResult.Value.ZoneConsumption;
        var chart = summaries.Count == 0 ? null : new ChartCardViewModel(
            "enterprise-meter-consumption-by-zone", "Consumption by zone", ChartKind.Bar,
            summaries.Select(item => item.ZoneCode).ToArray(),
            [new("This month (kWh)", summaries.Select(item => (double)item.TotalConsumptionKwh).ToArray())],
            "Monthly totals from the Backend enterprise dashboard.");
        return View("~/Views/Enterprise/MeterManagement.cshtml", new EnterpriseMetersPageViewModel(table, chart));
    }

    private async Task<IActionResult> LoadEnterpriseUsersAsync(CancellationToken cancellationToken)
    {
        var page = Math.Max(1, ReadIntQuery("page", 1));
        var pageSize = Math.Clamp(ReadIntQuery("pageSize", 10), 1, EnterprisePageSizeLimit);
        var requestedRole = Request.Query["filters[role]"].FirstOrDefault() ?? Request.Query["role"].FirstOrDefault();
        var selectedRole = string.Equals(requestedRole, "EndUser", StringComparison.OrdinalIgnoreCase) ? "EndUser" : "ZoneAdmin";
        var requestedYear = Request.Query["filters[year]"].FirstOrDefault() ?? Request.Query["year"].FirstOrDefault();
        var selectedYear = Math.Clamp(int.TryParse(requestedYear, out var parsedYear) ? parsedYear : DateTime.UtcNow.Year, 2000, 2200);
        var search = Request.Query["search"].FirstOrDefault();
        var status = NormalizeUserStatus(Request.Query["filters[status]"].FirstOrDefault());
        if (!string.IsNullOrWhiteSpace(Request.Query["filters[status]"]) && status is null)
        {
            return View("~/Views/Enterprise/UserRoleManagement.cshtml", new EnterpriseUsersPageViewModel(
                SelectedYear: selectedYear, SelectedRole: selectedRole,
                Error: Error("Choose a valid user status.", $"/enterprise/user-role-management?role={selectedRole}&year={selectedYear}")));
        }

        var sort = NormalizeUserSort(Request.Query["sort"].FirstOrDefault());
        var direction = NormalizeDirection(Request.Query["dir"].FirstOrDefault());
        var usersTask = _enterpriseApiClient.GetUsersAsync(page, pageSize, search, selectedRole, status, sort, direction, cancellationToken);
        var dashboardTask = _dashboardApiClient.GetEnterpriseDashboardAsync(selectedYear, cancellationToken);
        await Task.WhenAll(usersTask, dashboardTask);
        var usersResult = await usersTask;
        var dashboardResult = await dashboardTask;
        if (!usersResult.Success || usersResult.Value is null || !dashboardResult.Success || dashboardResult.Value is null)
        {
            return View("~/Views/Enterprise/UserRoleManagement.cshtml", new EnterpriseUsersPageViewModel(
                SelectedYear: selectedYear, SelectedRole: selectedRole,
                Error: Error(usersResult.Message ?? dashboardResult.Message ?? "User data could not be loaded.", $"/enterprise/user-role-management?role={selectedRole}&year={selectedYear}")));
        }

        var pagedUsers = usersResult.Value;
        var rows = pagedUsers.Items.Select(user => new DataTableRowViewModel(
            user.Id.ToString("D"),
            new Dictionary<string, string>
            {
                ["code"] = user.Code,
                ["name"] = user.Name,
                ["email"] = user.Email,
                ["role"] = user.Role,
                ["zone"] = user.ZoneName ?? "Unassigned",
                ["status"] = user.Status
            },
            Actions: ManagementActions($"{UserListUrl}/{user.Id:D}", user.Status, user.Code),
            Badges: new Dictionary<string, StatusBadgeViewModel> { ["status"] = UserBadge(user.Status) })).ToArray();
        var statusOptions = new[]
        {
            new FilterOptionViewModel(string.Empty, "All statuses"),
            new FilterOptionViewModel("Active", "Active"),
            new FilterOptionViewModel("Deactivated", "Deactivated")
        };
        var filters = new Dictionary<string, string> { ["status"] = status ?? string.Empty };
        var table = new DataTableViewModel(
            "/enterprise/user-role-management",
            [new("code", "ID"), new("name", "Name"), new("email", "Email"), new("role", "Role", Sortable: false), new("zone", "Zone", Sortable: false), new("status", "Status")],
            rows,
            new PaginationViewModel("/enterprise/user-role-management", pagedUsers.Page, pagedUsers.PageSize,
                pagedUsers.TotalCount, search, sort, direction, new Dictionary<string, string>
                {
                    ["status"] = status ?? string.Empty,
                    ["role"] = selectedRole,
                    ["year"] = selectedYear.ToString(CultureInfo.InvariantCulture)
                }),
            [new("status", "Status", status, statusOptions)]);
        var breakdown = dashboardResult.Value.UserBreakdown;
        var chart = new ChartCardViewModel(
            "enterprise-user-status-breakdown", _localizer["User status in {0}", breakdown.Year].Value, ChartKind.Donut,
            ["Active", "Deactivated"],
            [new("Users", new[] { breakdown.ActiveUsers, breakdown.DeactivatedUsers }.Select(value => (double)value).ToArray())],
            "Active users were created during the selected year; deactivated users were deactivated during it.");

        return View("~/Views/Enterprise/UserRoleManagement.cshtml", new EnterpriseUsersPageViewModel(
            table, chart, selectedYear, AvailableYears(), selectedRole));
    }

    private async Task<ApiResult<IReadOnlyList<EnterpriseUserApiDto>>> LoadAllUsersAsync(
        string? role, CancellationToken cancellationToken)
    {
        var first = await _enterpriseApiClient.GetUsersAsync(1, EnterprisePageSizeLimit, null, role, null, "name", "asc", cancellationToken);
        if (!first.Success || first.Value is null)
        {
            return ApiResult<IReadOnlyList<EnterpriseUserApiDto>>.FromError(first.Message ?? "Users could not be loaded.");
        }
        var users = first.Value.Items.ToList();
        for (var currentPage = 2; currentPage <= first.Value.TotalPages; currentPage++)
        {
            var next = await _enterpriseApiClient.GetUsersAsync(currentPage, EnterprisePageSizeLimit, null, role, null, "name", "asc", cancellationToken);
            if (!next.Success || next.Value is null)
            {
                return ApiResult<IReadOnlyList<EnterpriseUserApiDto>>.FromError(next.Message ?? "Users could not be loaded.");
            }
            users.AddRange(next.Value.Items);
        }
        return ApiResult<IReadOnlyList<EnterpriseUserApiDto>>.FromSuccess(users);
    }

    private async Task<ApiResult<IReadOnlyList<ZoneDto>>> LoadAllZonesAsync(CancellationToken cancellationToken)
    {
        var first = await _zonesApiClient.GetZonesAsync(1, EnterprisePageSizeLimit, null, null, "code", "asc", cancellationToken);
        if (!first.Success || first.Value is null)
        {
            return ApiResult<IReadOnlyList<ZoneDto>>.FromError(first.Message ?? "Zones could not be loaded.");
        }
        var zones = first.Value.Items.ToList();
        for (var currentPage = 2; currentPage <= first.Value.TotalPages; currentPage++)
        {
            var next = await _zonesApiClient.GetZonesAsync(currentPage, EnterprisePageSizeLimit, null, null, "code", "asc", cancellationToken);
            if (!next.Success || next.Value is null)
            {
                return ApiResult<IReadOnlyList<ZoneDto>>.FromError(next.Message ?? "Zones could not be loaded.");
            }
            zones.AddRange(next.Value.Items);
        }
        return ApiResult<IReadOnlyList<ZoneDto>>.FromSuccess(zones);
    }

    private static DataTableViewModel BuildEmbeddedTable(IReadOnlyList<DataTableColumnViewModel> columns,
        IReadOnlyList<DataTableRowViewModel> rows, string emptyMessage) =>
        new("#", columns, rows, new PaginationViewModel("#", 1, Math.Max(rows.Count, 1), rows.Count),
            EmptyMessage: emptyMessage, EnableSearch: false);

    private static IReadOnlyList<SelectOptionViewModel> ToUserOptions(IEnumerable<EnterpriseUserApiDto> users) =>
        [new(string.Empty, "Keep current administrator"),
            .. users.Where(user => string.Equals(user.Status, "Active", StringComparison.OrdinalIgnoreCase))
                .Select(user => new SelectOptionViewModel(user.Id.ToString("D"), user.Name))];

    private static IReadOnlyList<int> AvailableYears() =>
        Enumerable.Range(Math.Max(2000, DateTime.UtcNow.Year - 5), Math.Min(6, DateTime.UtcNow.Year - 2000 + 1)).Reverse().ToArray();

    private static ErrorStateViewModel Error(string message, string retryUrl) =>
        new(message, "Unable to load enterprise data", [new("Retry", retryUrl, "btn-outline-primary")]);

    private int ReadIntQuery(string key, int fallback) => int.TryParse(Request.Query[key].FirstOrDefault(), out var value) ? value : fallback;

    private static Guid? ParseOptionalId(string? value) => Guid.TryParse(value, out var id) && id != Guid.Empty ? id : null;
    private static DateOnly? ParseDate(string? value) => DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;
    private static string NormalizeDirection(string? direction) => string.Equals(direction, "desc", StringComparison.OrdinalIgnoreCase) ? "desc" : "asc";
    private static string? NormalizeMeterStatus(string? value) => value?.Trim().ToLowerInvariant() switch { "active" => "Active", "deactivated" => "Deactivated", "maintenance" => "Maintenance", _ => null };
    private static string? NormalizeUserStatus(string? value) => value?.Trim().ToLowerInvariant() switch { "active" => "Active", "deactivated" => "Deactivated", _ => null };
    private static string NormalizeMeterSort(string? value) => value?.ToLowerInvariant() switch { "owner" or "ownername" => "ownerName", "status" => "status", "lastreading" => "lastReading", "installed" or "installeddate" => "installedDate", _ => "meterNumber" };
    private static string NormalizeUserSort(string? value) => value?.ToLowerInvariant() switch { "name" => "name", "email" => "email", "status" => "status", _ => "code" };
    private static StatusBadgeViewModel MeterBadge(string value) => value.Trim().ToLowerInvariant() switch
    {
        "active" => new(StatusBadgeKind.Active, value),
        "maintenance" => new(StatusBadgeKind.Maintenance, value),
        _ => new(StatusBadgeKind.Deactivated, value)
    };
    private static StatusBadgeViewModel UserBadge(string value) => new(string.Equals(value, "Active", StringComparison.OrdinalIgnoreCase) ? StatusBadgeKind.Active : StatusBadgeKind.Deactivated, value);
    private static StatusBadgeViewModel SeverityBadge(string value) => value.ToLowerInvariant() switch { "critical" => new(StatusBadgeKind.Critical, value), "warning" => new(StatusBadgeKind.Warning, value), _ => new(StatusBadgeKind.Info, value) };
}
