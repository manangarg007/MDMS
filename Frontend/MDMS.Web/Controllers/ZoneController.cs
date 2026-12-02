using System.Globalization;
using MDMS.Web.Models.Api;
using MDMS.Web.Services.ApiClient;
using MDMS.Web.Services.DevContext;
using MDMS.Web.ViewModels.Shared;
using MDMS.Web.ViewModels.Zone;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.Web.Controllers;

[Route("zone")]
public sealed class ZoneController : Controller
{
    private const int DefaultPageSize = 10;
    private readonly IDashboardApiClient _dashboardApiClient;
    private readonly IMetersApiClient _metersApiClient;
    private readonly ICustomersApiClient _customersApiClient;
    private readonly IDevContext _devContext;
    private readonly ILogger<ZoneController> _logger;

    public ZoneController(
        IDashboardApiClient dashboardApiClient,
        IMetersApiClient metersApiClient,
        ICustomersApiClient customersApiClient,
        IDevContext devContext,
        ILogger<ZoneController> logger)
    {
        _dashboardApiClient = dashboardApiClient;
        _metersApiClient = metersApiClient;
        _customersApiClient = customersApiClient;
        _devContext = devContext;
        _logger = logger;
    }

    [HttpGet("dashboard")]
    public IActionResult Dashboard()
    {
        var viewModel = ZoneDashboardPageViewModel.CreateLoading("/zone/dashboard/data");
        return View("~/Views/Zone/Dashboard.cshtml", viewModel);
    }

    [HttpGet("dashboard/data")]
    public async Task<IActionResult> DashboardData(
        [FromQuery] string? range = "week",
        CancellationToken cancellationToken = default)
    {
        if (!TryNormalizeDashboardRange(range, out var selectedRange))
        {
            return BadRequest(new { message = "Range must be week or month." });
        }

        if (!TryGetZoneId(out var zoneId))
        {
            return StatusCode(503, new
            {
                message = "The development zone ID is not configured. Set Development:ZoneId to a seeded zone's GUID."
            });
        }

        var result = await _dashboardApiClient.GetZoneDashboardAsync(zoneId, selectedRange, cancellationToken);
        if (!result.Success || result.Value is null)
        {
            var statusCode = result.NotFound ? StatusCodes.Status404NotFound : StatusCodes.Status502BadGateway;
            if (result.Problem?.Status is int problemStatus && problemStatus is >= 400 and <= 599)
            {
                statusCode = problemStatus;
            }

            return StatusCode(statusCode, new { message = result.Message ?? "The zone dashboard could not be loaded." });
        }

        return Json(ZoneDashboardDataViewModel.FromApi(result.Value, selectedRange));
    }

    [HttpGet("meters")]
    public async Task<IActionResult> Meters(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = DefaultPageSize,
        [FromQuery] string? search = null,
        [FromQuery(Name = "filters[status]")] string? status = null,
        [FromQuery] string? sort = null,
        [FromQuery(Name = "dir")] string? direction = null,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        status = NormalizeMeterStatus(status);
        if (status is null && !string.IsNullOrWhiteSpace(Request.Query["filters[status]"]))
        {
            return BadRequest("Meter status filter must be Active or Deactivated.");
        }

        if (!TryGetZoneId(out var zoneId))
        {
            return View("~/Views/Zone/MeterManagement.cshtml", new ZoneMetersPageViewModel(
                Error: CreatePageError("The development zone ID is not configured. Set Development:ZoneId to a seeded zone's GUID.")));
        }

        var sortBy = NormalizeMeterSort(sort);
        var sortDirection = string.Equals(direction, "desc", StringComparison.OrdinalIgnoreCase) ? "desc" : "asc";

        try
        {
            var meters = await _metersApiClient.GetMetersAsync(
                new MeterQueryRequest(zoneId, null, page, pageSize, search, status, null, sortBy, sortDirection),
                cancellationToken);

            var rows = meters.Items.Select(meter =>
            {
                var isActive = string.Equals(meter.Status, "Active", StringComparison.OrdinalIgnoreCase);
                var toggleLabel = isActive ? "Deactivate" : "Activate";
                var toggleClass = isActive ? "btn-sm btn-outline-danger" : "btn-sm btn-outline-success";
                var keyToken = meter.Id.ToString("N");

                return new DataTableRowViewModel(
                    meter.Id.ToString("D"),
                    new Dictionary<string, string>
                    {
                        ["meterNumber"] = meter.MeterNumber,
                        ["ownerName"] = meter.OwnerName,
                        ["status"] = meter.Status,
                        ["lastReading"] = FormatLastReading(meter.LastReading, meter.LastReadingAtUtc)
                    },
                    [
                        new DataTableActionViewModel("View Details", $"/zone/meters/{meter.Id:D}", "btn btn-sm btn-outline-primary"),
                        new DataTableActionViewModel(
                            "Edit",
                            "#",
                            ConfirmDialog: new ConfirmDialogViewModel(
                                "Edit",
                                "btn-sm btn-outline-secondary",
                                new ModalViewModel(
                                    $"edit-meter-{keyToken}",
                                    $"Edit {meter.MeterNumber}",
                                    "Editing meter details is not available in Phase 1. No changes will be saved.",
                                    "Close"))),
                        new DataTableActionViewModel(
                            toggleLabel,
                            "#",
                            ConfirmDialog: new ConfirmDialogViewModel(
                                toggleLabel,
                                toggleClass,
                                new ModalViewModel(
                                    $"toggle-meter-{keyToken}",
                                    $"{toggleLabel} {meter.MeterNumber}",
                                    $"Changing meter status to {(isActive ? "Deactivated" : "Active")} is not available in Phase 1. No changes will be saved.",
                                    "Cancel",
                                    "Confirm (no-op)")))
                    ],
                    new Dictionary<string, StatusBadgeViewModel>
                    {
                        ["status"] = new(isActive ? StatusBadgeKind.Active : StatusBadgeKind.Deactivated, meter.Status)
                    });
            }).ToArray();

            var table = new DataTableViewModel(
                "/zone/meters",
                [
                    new("meterNumber", "Meter ID"),
                    new("ownerName", "Owner"),
                    new("status", "Status"),
                    new("lastReading", "Last reading")
                ],
                rows,
                new PaginationViewModel(
                    "/zone/meters",
                    meters.Page,
                    meters.PageSize,
                    meters.TotalCount,
                    search,
                    sortBy,
                    sortDirection,
                    new Dictionary<string, string> { ["status"] = status ?? string.Empty }),
                [
                    new DataTableFilterViewModel("status", "Status", status, [
                        new(string.Empty, "All statuses"),
                        new("Active", "Active"),
                        new("Deactivated", "Deactivated")
                    ])
                ],
                EmptyMessage: "No meters in this zone match the current search or filter.");

            return View("~/Views/Zone/MeterManagement.cshtml", new ZoneMetersPageViewModel(Table: table));
        }
        catch (ApiClientException ex)
        {
            _logger.LogWarning(ex, "Failed to load meters for zone {ZoneId}.", zoneId);
            return View("~/Views/Zone/MeterManagement.cshtml", new ZoneMetersPageViewModel(
                Error: CreatePageError(ex.Message)));
        }
    }

    [HttpGet("meter-management")]
    public IActionResult MeterManagement() => Redirect("/zone/meters");

    [HttpGet("meters/add")]
    public async Task<IActionResult> AddMeter(CancellationToken cancellationToken = default)
    {
        if (!TryGetZoneId(out var zoneId))
        {
            return View("~/Views/Zone/AddMeter.cshtml", new AddMeterPageViewModel(
                new AddMeterInput(),
                [],
                Error: CreatePageError("The development zone ID is not configured. Set Development:ZoneId to a seeded zone's GUID.")));
        }

        try
        {
            var owners = await LoadZoneOwnerOptionsAsync(zoneId, cancellationToken);
            return View("~/Views/Zone/AddMeter.cshtml", new AddMeterPageViewModel(new AddMeterInput(), owners));
        }
        catch (ApiClientException ex)
        {
            _logger.LogWarning(ex, "Failed to load zone customers for Add Meter in zone {ZoneId}.", zoneId);
            return View("~/Views/Zone/AddMeter.cshtml", new AddMeterPageViewModel(
                new AddMeterInput(),
                [],
                Error: CreatePageError(ex.Message)));
        }
    }

    [HttpPost("meters/add")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddMeter(
        [Bind(Prefix = "Form")] AddMeterInput form,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetZoneId(out var zoneId))
        {
            return View("~/Views/Zone/AddMeter.cshtml", new AddMeterPageViewModel(
                form,
                [],
                Error: CreatePageError("The development zone ID is not configured. Set Development:ZoneId to a seeded zone's GUID.")));
        }

        IReadOnlyList<SelectOptionViewModel> owners;
        try
        {
            owners = await LoadZoneOwnerOptionsAsync(zoneId, cancellationToken);
        }
        catch (ApiClientException ex)
        {
            _logger.LogWarning(ex, "Failed to load zone customers for Add Meter validation in zone {ZoneId}.", zoneId);
            return View("~/Views/Zone/AddMeter.cshtml", new AddMeterPageViewModel(
                form,
                [],
                Error: CreatePageError(ex.Message)));
        }

        if (form.OwnerId is Guid ownerId && owners.All(option => !string.Equals(option.Value, ownerId.ToString("D"), StringComparison.OrdinalIgnoreCase)))
        {
            ModelState.AddModelError("Form.OwnerId", "Selected customer does not belong to the development zone.");
        }

        var notice = ModelState.IsValid
            ? $"Validation passed for meter {form.MeterNumber.Trim()}. New meters are not saved in Phase 1."
            : null;

        return View("~/Views/Zone/AddMeter.cshtml", new AddMeterPageViewModel(form, owners, NoticeMessage: notice));
    }

    [HttpGet("meters/{id:guid}")]
    public async Task<IActionResult> MeterDetails(Guid id, CancellationToken cancellationToken = default)
    {
        if (!TryGetZoneId(out var zoneId))
        {
            return View("~/Views/Zone/MeterDetails.cshtml", new MeterDetailsPageViewModel(
                Error: CreatePageError("The development zone ID is not configured. Set Development:ZoneId to a seeded zone's GUID.")));
        }

        try
        {
            var meter = await _metersApiClient.GetMeterByIdAsync(id, cancellationToken);
            if (meter is null || meter.ZoneId != zoneId)
            {
                return NotFound();
            }

            var orderedReadings = meter.RecentReadings
                .OrderBy(reading => reading.ReadingTimestampUtc)
                .ToArray();

            var usageChart = new ChartCardViewModel(
                "zone-meter-usage-chart",
                "Recent usage",
                ChartKind.Line,
                orderedReadings.Select(r => r.ReadingTimestampUtc.ToLocalTime().ToString("MMM d HH:mm", CultureInfo.CurrentCulture)).ToArray(),
                [
                    new("Consumption (kWh)", orderedReadings.Select(r => (double)r.Consumption).ToArray())
                ],
                "Recent consumption readings recorded for this meter.");

            var readingRows = meter.RecentReadings
                .OrderByDescending(r => r.ReadingTimestampUtc)
                .Select(r => new DataTableRowViewModel(
                    r.Id.ToString("D"),
                    new Dictionary<string, string>
                    {
                        ["timestamp"] = r.ReadingTimestampUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.CurrentCulture),
                        ["reading"] = r.ReadingValue.ToString("N2", CultureInfo.CurrentCulture),
                        ["consumption"] = r.Consumption.ToString("N2", CultureInfo.CurrentCulture),
                        ["source"] = r.Source,
                        ["notes"] = r.Notes ?? string.Empty
                    })).ToArray();

            var readingsTable = new DataTableViewModel(
                $"/zone/meters/{id:D}",
                [
                    new("timestamp", "Recorded", Sortable: false),
                    new("reading", "Reading", Sortable: false),
                    new("consumption", "Consumption (kWh)", Sortable: false),
                    new("source", "Source", Sortable: false),
                    new("notes", "Notes", Sortable: false)
                ],
                readingRows,
                new PaginationViewModel($"/zone/meters/{id:D}", 1, Math.Max(1, readingRows.Length), readingRows.Length),
                EmptyMessage: "No recent readings are available for this meter.",
                EnableSearch: false);

            return View("~/Views/Zone/MeterDetails.cshtml", new MeterDetailsPageViewModel(meter, usageChart, readingsTable));
        }
        catch (ApiClientException ex)
        {
            _logger.LogWarning(ex, "Failed to load meter {MeterId} for zone {ZoneId}.", id, zoneId);
            return View("~/Views/Zone/MeterDetails.cshtml", new MeterDetailsPageViewModel(
                Error: CreatePageError(ex.Message)));
        }
    }

    [HttpGet("users")]
    public async Task<IActionResult> Users(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = DefaultPageSize,
        [FromQuery] string? search = null,
        [FromQuery(Name = "filters[status]")] string? status = null,
        [FromQuery] string? sort = null,
        [FromQuery(Name = "dir")] string? direction = null,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        status = NormalizeUserStatus(status);
        if (status is null && !string.IsNullOrWhiteSpace(Request.Query["filters[status]"]))
        {
            return BadRequest("Customer status filter must be Active or Deactivated.");
        }

        if (!TryGetZoneId(out var zoneId))
        {
            return View("~/Views/Zone/UserManagement.cshtml", new ZoneUsersPageViewModel(
                Error: CreatePageError("The development zone ID is not configured. Set Development:ZoneId to a seeded zone's GUID.")));
        }

        var sortBy = NormalizeUserSort(sort);
        var sortDirection = string.Equals(direction, "desc", StringComparison.OrdinalIgnoreCase) ? "desc" : "asc";

        try
        {
            var customers = await _customersApiClient.GetCustomersAsync(
                new CustomerQueryRequest(zoneId, page, pageSize, search, status, sortBy, sortDirection),
                cancellationToken);

            var rows = customers.Items.Select(customer =>
            {
                var isActive = string.Equals(customer.Status, "Active", StringComparison.OrdinalIgnoreCase);
                return new DataTableRowViewModel(
                    customer.Id.ToString("D"),
                    new Dictionary<string, string>
                    {
                        ["code"] = customer.Code,
                        ["name"] = customer.Name,
                        ["email"] = customer.Email,
                        ["phone"] = string.IsNullOrWhiteSpace(customer.Phone) ? "—" : customer.Phone,
                        ["meterCount"] = customer.MeterCount.ToString(CultureInfo.InvariantCulture),
                        ["status"] = customer.Status
                    },
                    [
                        new DataTableActionViewModel("View", $"/zone/users/{customer.Id:D}", "btn btn-sm btn-outline-primary")
                    ],
                    new Dictionary<string, StatusBadgeViewModel>
                    {
                        ["status"] = new(isActive ? StatusBadgeKind.Active : StatusBadgeKind.Deactivated, customer.Status)
                    });
            }).ToArray();

            var table = new DataTableViewModel(
                "/zone/users",
                [
                    new("code", "ID"),
                    new("name", "Name"),
                    new("email", "Email"),
                    new("phone", "Phone", Sortable: false),
                    new("meterCount", "Meters", Sortable: false),
                    new("status", "Status")
                ],
                rows,
                new PaginationViewModel(
                    "/zone/users",
                    customers.Page,
                    customers.PageSize,
                    customers.TotalCount,
                    search,
                    sortBy,
                    sortDirection,
                    new Dictionary<string, string> { ["status"] = status ?? string.Empty }),
                [
                    new DataTableFilterViewModel("status", "Status", status, [
                        new(string.Empty, "All statuses"),
                        new("Active", "Active"),
                        new("Deactivated", "Deactivated")
                    ])
                ],
                EmptyMessage: "No customers in this zone match the current search or filter.");

            return View("~/Views/Zone/UserManagement.cshtml", new ZoneUsersPageViewModel(Table: table));
        }
        catch (ApiClientException ex)
        {
            _logger.LogWarning(ex, "Failed to load customers for zone {ZoneId}.", zoneId);
            return View("~/Views/Zone/UserManagement.cshtml", new ZoneUsersPageViewModel(
                Error: CreatePageError(ex.Message)));
        }
    }

    [HttpGet("user-management")]
    public IActionResult UserManagement() => Redirect("/zone/users");

    [HttpGet("users/{id:guid}")]
    public async Task<IActionResult> UserDetails(Guid id, CancellationToken cancellationToken = default)
    {
        if (!TryGetZoneId(out var zoneId))
        {
            return View("~/Views/Zone/UserDetails.cshtml", new ZoneUserDetailsPageViewModel(
                Error: CreatePageError("The development zone ID is not configured. Set Development:ZoneId to a seeded zone's GUID.")));
        }

        try
        {
            var customer = await _customersApiClient.GetCustomerByIdAsync(id, cancellationToken);
            if (customer is null || customer.ZoneId != zoneId)
            {
                return NotFound();
            }

            var meterRows = customer.Meters.Select(meter =>
            {
                var isActive = string.Equals(meter.Status, "Active", StringComparison.OrdinalIgnoreCase);
                return new DataTableRowViewModel(
                    meter.Id.ToString("D"),
                    new Dictionary<string, string>
                    {
                        ["meterNumber"] = meter.MeterNumber,
                        ["address"] = meter.Address,
                        ["tariffCategory"] = meter.TariffCategory,
                        ["lastReading"] = FormatLastReading(meter.LastReading, meter.LastReadingAtUtc),
                        ["status"] = meter.Status
                    },
                    [
                        new DataTableActionViewModel("View Meter", $"/zone/meters/{meter.Id:D}", "btn btn-sm btn-outline-primary")
                    ],
                    new Dictionary<string, StatusBadgeViewModel>
                    {
                        ["status"] = new(isActive ? StatusBadgeKind.Active : StatusBadgeKind.Deactivated, meter.Status)
                    });
            }).ToArray();

            var metersTable = new DataTableViewModel(
                $"/zone/users/{id:D}",
                [
                    new("meterNumber", "Meter ID", Sortable: false),
                    new("address", "Address", Sortable: false),
                    new("tariffCategory", "Tariff", Sortable: false),
                    new("lastReading", "Last reading", Sortable: false),
                    new("status", "Status", Sortable: false)
                ],
                meterRows,
                new PaginationViewModel($"/zone/users/{id:D}", 1, Math.Max(1, meterRows.Length), meterRows.Length),
                EmptyMessage: "No meters are assigned to this customer.",
                EnableSearch: false);

            return View("~/Views/Zone/UserDetails.cshtml", new ZoneUserDetailsPageViewModel(customer, metersTable));
        }
        catch (ApiClientException ex)
        {
            _logger.LogWarning(ex, "Failed to load customer {CustomerId} for zone {ZoneId}.", id, zoneId);
            return View("~/Views/Zone/UserDetails.cshtml", new ZoneUserDetailsPageViewModel(
                Error: CreatePageError(ex.Message)));
        }
    }

    [HttpGet("reports-analytics")]
    public IActionResult ReportsAnalytics() => View("~/Views/Zone/ReportsAnalytics.cshtml");

    [HttpGet("alerts")]
    public IActionResult Alerts() => View("~/Views/Zone/Alerts.cshtml");

    [HttpGet("settings")]
    public IActionResult Settings() => View("~/Views/Zone/Settings.cshtml");

    private bool TryGetZoneId(out Guid zoneId)
    {
        if (Guid.TryParse(_devContext.DevelopmentZoneId, out zoneId) && zoneId != Guid.Empty)
        {
            return true;
        }

        _logger.LogError("Zone page cannot load because Development:ZoneId is missing or invalid.");
        zoneId = Guid.Empty;
        return false;
    }

    private async Task<IReadOnlyList<SelectOptionViewModel>> LoadZoneOwnerOptionsAsync(
        Guid zoneId,
        CancellationToken cancellationToken)
    {
        var customers = await _customersApiClient.GetCustomersAsync(
            new CustomerQueryRequest(zoneId, 1, 100, SortBy: "name", SortDirection: "asc"),
            cancellationToken);

        return customers.Items
            .Select(c => new SelectOptionViewModel(c.Id.ToString("D"), $"{c.Name} ({c.Code})"))
            .ToArray();
    }

    private static ErrorStateViewModel CreatePageError(string message) =>
        new(message, "Unable to load zone data", [new("Retry", "#", "btn-outline-primary")]);

    private static bool TryNormalizeDashboardRange(string? range, out string normalizedRange)
    {
        normalizedRange = range?.Trim().ToLowerInvariant() ?? string.Empty;
        return normalizedRange is "week" or "month";
    }

    private static string? NormalizeMeterStatus(string? status) =>
        status?.Trim().ToLowerInvariant() switch
        {
            "active" => "Active",
            "deactivated" => "Deactivated",
            _ => null
        };

    private static string NormalizeMeterSort(string? sort) =>
        sort?.Trim().ToLowerInvariant() switch
        {
            "ownername" => "ownerName",
            "status" => "status",
            "lastreading" => "lastReading",
            _ => "meterNumber"
        };

    private static string? NormalizeUserStatus(string? status) =>
        status?.Trim().ToLowerInvariant() switch
        {
            "active" => "Active",
            "deactivated" => "Deactivated",
            _ => null
        };

    private static string NormalizeUserSort(string? sort) =>
        sort?.Trim().ToLowerInvariant() switch
        {
            "code" => "code",
            "email" => "email",
            "status" => "status",
            _ => "name"
        };

    private static string FormatLastReading(decimal reading, DateTimeOffset? readingAtUtc) =>
        readingAtUtc is DateTimeOffset timestamp
            ? $"{reading:N2} kWh ({timestamp.ToLocalTime():yyyy-MM-dd})"
            : $"{reading:N2} kWh";
}
