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
public sealed class ZoneController : Controller
{
    private const int DefaultPageSize = 10;
    private readonly IDashboardApiClient _dashboardApiClient;
    private readonly IMetersApiClient _metersApiClient;
    private readonly ICustomersApiClient _customersApiClient;
    private readonly ILogger<ZoneController> _logger;

    public ZoneController(
        IDashboardApiClient dashboardApiClient,
        IMetersApiClient metersApiClient,
        ICustomersApiClient customersApiClient,
        ILogger<ZoneController> logger)
    {
        _dashboardApiClient = dashboardApiClient;
        _metersApiClient = metersApiClient;
        _customersApiClient = customersApiClient;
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
                message = "Your assigned zone could not be identified. Please sign in again."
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
                Error: CreatePageError("Your assigned zone could not be identified. Please sign in again.")));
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
                        new DataTableActionViewModel("Edit", $"/zone/meters/{meter.Id:D}/edit", "btn btn-sm btn-outline-secondary"),
                        new DataTableActionViewModel(
                            toggleLabel,
                            "#",
                            ConfirmDialog: new ConfirmDialogViewModel(
                                toggleLabel,
                                toggleClass,
                                new ModalViewModel(
                                    $"toggle-meter-{keyToken}",
                                    $"{toggleLabel} {meter.MeterNumber}",
                                    $"Change the status of meter {meter.MeterNumber} to {(isActive ? "Deactivated" : "Active")}?",
                                    "Cancel",
                                    toggleLabel,
                                    FormAction: $"/zone/meters/{meter.Id:D}/status",
                                    FormFieldName: "Status",
                                    FormFieldValue: isActive ? "Deactivated" : "Active",
                                    ConfirmButtonCssClass: isActive ? "btn-danger" : "btn-success")))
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
                EmptyMessage: "No meters in this zone match the current search or filter.",
                ShowApplyButton: false);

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
                Error: CreatePageError("Your assigned zone could not be identified. Please sign in again.")));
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
                Error: CreatePageError("Your assigned zone could not be identified. Please sign in again.")));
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
            ModelState.AddModelError("Form.OwnerId", "Selected customer does not belong to your assigned zone.");
        }

        if (!ModelState.IsValid)
        {
            return View("~/Views/Zone/AddMeter.cshtml", new AddMeterPageViewModel(form, owners));
        }

        try
        {
            await _metersApiClient.CreateMeterAsync(
                new CreateMeterApiRequest(
                    form.MeterNumber.Trim(),
                    form.OwnerId!.Value,
                    ZoneId: null,
                    form.Address.Trim(),
                    form.InstalledDate!.Value,
                    form.TariffCategory,
                    LastReading: 0m,
                    form.Status),
                cancellationToken);

            TempData["ZoneSuccessMessage"] = $"Meter {form.MeterNumber.Trim()} was created.";
            return RedirectToAction(nameof(Meters));
        }
        catch (ApiClientException ex)
        {
            AddApiErrorsToModelState(ex, "meterNumber", "ownerId", "address", "installedDate", "tariffCategory", "lastReading");
            _logger.LogWarning(ex, "Failed to create a meter for zone {ZoneId}.", zoneId);
            return View("~/Views/Zone/AddMeter.cshtml", new AddMeterPageViewModel(form, owners));
        }
    }

    [HttpPost("meters/{id:guid}/status")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetMeterStatus(
        Guid id,
        [FromForm] string status,
        CancellationToken cancellationToken = default)
    {
        var requestedStatus = NormalizeMeterStatus(status);
        if (!TryGetZoneId(out var zoneId) || requestedStatus is null)
        {
            TempData["ZoneErrorMessage"] = requestedStatus is null
                ? "Select a valid meter status."
                : "Your assigned zone could not be identified. Please sign in again.";
            return RedirectToAction(nameof(Meters));
        }

        try
        {
            var meter = await _metersApiClient.GetMeterByIdAsync(id, cancellationToken);
            if (meter is null || meter.ZoneId != zoneId)
            {
                return NotFound();
            }

            await _metersApiClient.SetMeterStatusAsync(id, new SetMeterStatusApiRequest(requestedStatus), cancellationToken);
            TempData["ZoneSuccessMessage"] = $"Meter {meter.MeterNumber} is now {requestedStatus.ToLowerInvariant()}.";
        }
        catch (ApiClientException ex)
        {
            _logger.LogWarning(ex, "Failed to change meter {MeterId} status in zone {ZoneId}.", id, zoneId);
            TempData["ZoneErrorMessage"] = ex.Message;
        }

        return RedirectToAction(nameof(Meters));
    }

    [HttpGet("meters/{id:guid}/edit")]
    public async Task<IActionResult> EditMeter(Guid id, CancellationToken cancellationToken = default)
    {
        if (!TryGetZoneId(out var zoneId)) return Forbid();

        try
        {
            var meter = await _metersApiClient.GetMeterByIdAsync(id, cancellationToken);
            if (meter is null || meter.ZoneId != zoneId) return NotFound();

            var owners = await LoadZoneOwnerOptionsAsync(zoneId, cancellationToken);
            var form = new EditMeterInput
            {
                MeterNumber = meter.MeterNumber,
                OwnerId = meter.OwnerId,
                Address = meter.Address,
                InstalledDate = meter.InstalledDate,
                TariffCategory = meter.TariffCategory,
                LastReading = meter.LastReading
            };

            return View("~/Views/Zone/EditMeter.cshtml", new EditMeterPageViewModel(id, form, owners));
        }
        catch (ApiClientException ex)
        {
            _logger.LogWarning(ex, "Failed to load meter {MeterId} for editing in zone {ZoneId}.", id, zoneId);
            return View("~/Views/Zone/EditMeter.cshtml", new EditMeterPageViewModel(
                id,
                new EditMeterInput(),
                [],
                CreatePageError(ex.Message)));
        }
    }

    [HttpPost("meters/{id:guid}/edit")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditMeter(
        Guid id,
        [Bind(Prefix = "Form")] EditMeterInput form,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetZoneId(out var zoneId)) return Forbid();

        IReadOnlyList<SelectOptionViewModel> owners;
        try
        {
            var meter = await _metersApiClient.GetMeterByIdAsync(id, cancellationToken);
            if (meter is null || meter.ZoneId != zoneId) return NotFound();
            owners = await LoadZoneOwnerOptionsAsync(zoneId, cancellationToken);
        }
        catch (ApiClientException ex)
        {
            _logger.LogWarning(ex, "Failed to load meter edit dependencies for {MeterId} in zone {ZoneId}.", id, zoneId);
            return View("~/Views/Zone/EditMeter.cshtml", new EditMeterPageViewModel(
                id,
                form,
                [],
                CreatePageError(ex.Message)));
        }

        if (form.OwnerId is Guid ownerId && owners.All(option => !string.Equals(option.Value, ownerId.ToString("D"), StringComparison.OrdinalIgnoreCase)))
        {
            ModelState.AddModelError("Form.OwnerId", "Select a customer assigned to your zone.");
        }

        if (!ModelState.IsValid)
        {
            return View("~/Views/Zone/EditMeter.cshtml", new EditMeterPageViewModel(id, form, owners));
        }

        try
        {
            await _metersApiClient.UpdateMeterAsync(
                id,
                new UpdateMeterApiRequest(
                    form.MeterNumber.Trim(),
                    form.OwnerId!.Value,
                    ZoneId: null,
                    form.Address.Trim(),
                    form.InstalledDate!.Value,
                    form.TariffCategory,
                    form.LastReading),
                cancellationToken);

            TempData["ZoneSuccessMessage"] = $"Meter {form.MeterNumber.Trim()} was updated.";
            return RedirectToAction(nameof(Meters));
        }
        catch (ApiClientException ex)
        {
            AddApiErrorsToModelState(ex, "meterNumber", "ownerId", "address", "installedDate", "tariffCategory", "lastReading");
            _logger.LogWarning(ex, "Failed to update meter {MeterId} in zone {ZoneId}.", id, zoneId);
            return View("~/Views/Zone/EditMeter.cshtml", new EditMeterPageViewModel(id, form, owners));
        }
    }

    [HttpGet("meters/{id:guid}")]
    public async Task<IActionResult> MeterDetails(Guid id, CancellationToken cancellationToken = default)
    {
        if (!TryGetZoneId(out var zoneId))
        {
            return View("~/Views/Zone/MeterDetails.cshtml", new MeterDetailsPageViewModel(
                Error: CreatePageError("Your assigned zone could not be identified. Please sign in again.")));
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
                Error: CreatePageError("Your assigned zone could not be identified. Please sign in again.")));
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
                var toggleLabel = isActive ? "Deactivate" : "Activate";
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
                        new DataTableActionViewModel("View", $"/zone/users/{customer.Id:D}", "btn btn-sm btn-outline-primary"),
                        new DataTableActionViewModel("Edit", $"/zone/users/{customer.Id:D}/edit", "btn btn-sm btn-outline-secondary"),
                        new DataTableActionViewModel(
                            toggleLabel,
                            "#",
                            ConfirmDialog: new ConfirmDialogViewModel(
                                toggleLabel,
                                isActive ? "btn-sm btn-outline-danger" : "btn-sm btn-outline-success",
                                new ModalViewModel(
                                    $"toggle-customer-{customer.Id:N}",
                                    $"{toggleLabel} {customer.Name}?",
                                    $"Change {customer.Name}'s account status to {(isActive ? "Deactivated" : "Active")}?",
                                    "Cancel",
                                    toggleLabel,
                                    FormAction: $"/zone/users/{customer.Id:D}/status",
                                    FormFieldName: "Status",
                                    FormFieldValue: isActive ? "Deactivated" : "Active",
                                    ConfirmButtonCssClass: isActive ? "btn-danger" : "btn-success")))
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

    [HttpGet("users/add")]
    public IActionResult AddCustomer()
    {
        if (!TryGetZoneId(out _)) return Forbid();
        return View("~/Views/Zone/CustomerForm.cshtml", new CustomerFormPageViewModel(new CustomerFormInput()));
    }

    [HttpPost("users/add")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddCustomer(
        [Bind(Prefix = "Form")] CustomerFormInput form,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetZoneId(out var zoneId)) return Forbid();
        if (!ModelState.IsValid)
            return View("~/Views/Zone/CustomerForm.cshtml", new CustomerFormPageViewModel(form));

        try
        {
            await _customersApiClient.CreateCustomerAsync(
                new CreateCustomerApiRequest(form.Name.Trim(), form.Email.Trim(), form.Phone?.Trim()),
                cancellationToken);
            TempData["ZoneSuccessMessage"] = $"Customer {form.Name.Trim()} was created.";
            return RedirectToAction(nameof(Users));
        }
        catch (ApiClientException ex)
        {
            AddApiErrorsToModelState(ex, "name", "email", "phone");
            _logger.LogWarning(ex, "Failed to create a customer for zone {ZoneId}.", zoneId);
            return View("~/Views/Zone/CustomerForm.cshtml", new CustomerFormPageViewModel(form));
        }
    }

    [HttpGet("users/{id:guid}/edit")]
    public async Task<IActionResult> EditCustomer(Guid id, CancellationToken cancellationToken = default)
    {
        if (!TryGetZoneId(out var zoneId)) return Forbid();

        try
        {
            var customer = await _customersApiClient.GetCustomerByIdAsync(id, cancellationToken);
            if (customer is null || customer.ZoneId != zoneId) return NotFound();
            return View("~/Views/Zone/CustomerForm.cshtml", new CustomerFormPageViewModel(
                new CustomerFormInput { Name = customer.Name, Email = customer.Email, Phone = customer.Phone },
                id));
        }
        catch (ApiClientException ex)
        {
            _logger.LogWarning(ex, "Failed to load customer {CustomerId} for editing in zone {ZoneId}.", id, zoneId);
            return View("~/Views/Zone/CustomerForm.cshtml", new CustomerFormPageViewModel(
                new CustomerFormInput(), id, CreatePageError(ex.Message)));
        }
    }

    [HttpPost("users/{id:guid}/edit")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditCustomer(
        Guid id,
        [Bind(Prefix = "Form")] CustomerFormInput form,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetZoneId(out var zoneId)) return Forbid();

        try
        {
            var existing = await _customersApiClient.GetCustomerByIdAsync(id, cancellationToken);
            if (existing is null || existing.ZoneId != zoneId) return NotFound();
        }
        catch (ApiClientException ex)
        {
            _logger.LogWarning(ex, "Failed to verify customer {CustomerId} before update in zone {ZoneId}.", id, zoneId);
            return View("~/Views/Zone/CustomerForm.cshtml", new CustomerFormPageViewModel(form, id, CreatePageError(ex.Message)));
        }

        if (!ModelState.IsValid)
            return View("~/Views/Zone/CustomerForm.cshtml", new CustomerFormPageViewModel(form, id));

        try
        {
            await _customersApiClient.UpdateCustomerAsync(
                id,
                new UpdateCustomerApiRequest(form.Name.Trim(), form.Email.Trim(), form.Phone?.Trim()),
                cancellationToken);
            TempData["ZoneSuccessMessage"] = $"Customer {form.Name.Trim()} was updated.";
            return RedirectToAction(nameof(Users));
        }
        catch (ApiClientException ex)
        {
            AddApiErrorsToModelState(ex, "name", "email", "phone");
            _logger.LogWarning(ex, "Failed to update customer {CustomerId} in zone {ZoneId}.", id, zoneId);
            return View("~/Views/Zone/CustomerForm.cshtml", new CustomerFormPageViewModel(form, id));
        }
    }

    [HttpPost("users/{id:guid}/status")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetCustomerStatus(
        Guid id,
        [FromForm] string status,
        CancellationToken cancellationToken = default)
    {
        var requestedStatus = NormalizeUserStatus(status);
        if (!TryGetZoneId(out var zoneId) || requestedStatus is null)
        {
            TempData["ZoneErrorMessage"] = requestedStatus is null
                ? "Select a valid customer status."
                : "Your assigned zone could not be identified. Please sign in again.";
            return RedirectToAction(nameof(Users));
        }

        try
        {
            var customer = await _customersApiClient.GetCustomerByIdAsync(id, cancellationToken);
            if (customer is null || customer.ZoneId != zoneId) return NotFound();

            await _customersApiClient.SetCustomerStatusAsync(id, new SetCustomerStatusApiRequest(requestedStatus), cancellationToken);
            TempData["ZoneSuccessMessage"] = $"Customer {customer.Name} is now {requestedStatus.ToLowerInvariant()}.";
        }
        catch (ApiClientException ex)
        {
            _logger.LogWarning(ex, "Failed to change customer {CustomerId} status in zone {ZoneId}.", id, zoneId);
            TempData["ZoneErrorMessage"] = ex.Message;
        }

        return RedirectToAction(nameof(Users));
    }

    [HttpGet("users/{id:guid}")]
    public async Task<IActionResult> UserDetails(Guid id, CancellationToken cancellationToken = default)
    {
        if (!TryGetZoneId(out var zoneId))
        {
            return View("~/Views/Zone/UserDetails.cshtml", new ZoneUserDetailsPageViewModel(
                Error: CreatePageError("Your assigned zone could not be identified. Please sign in again.")));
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
    public IActionResult ReportsAnalytics() => Redirect("/zone/reports");

    private bool TryGetZoneId(out Guid zoneId)
    {
        if (Guid.TryParse(User.FindFirstValue("zoneId"), out zoneId) && zoneId != Guid.Empty)
        {
            return true;
        }

        _logger.LogError("Zone page cannot load because the authenticated zone ID claim is missing or invalid.");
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

    private void AddApiErrorsToModelState(ApiClientException exception, params string[] formFields)
    {
        ModelState.AddModelError(string.Empty, exception.Message);
        var allowedFields = new HashSet<string>(formFields, StringComparer.OrdinalIgnoreCase);

        foreach (var (apiField, messages) in exception.FieldErrors)
        {
            var normalizedField = apiField.Split('.', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? apiField;
            var propertyName = normalizedField.Length == 0
                ? normalizedField
                : char.ToUpperInvariant(normalizedField[0]) + normalizedField[1..];

            if (allowedFields.Contains(normalizedField))
            {
                foreach (var message in messages)
                    ModelState.AddModelError($"Form.{propertyName}", message);
            }
            else
            {
                foreach (var message in messages)
                    ModelState.AddModelError(string.Empty, message);
            }
        }
    }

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
