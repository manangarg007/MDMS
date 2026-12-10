using System.Globalization;
using System.Security.Claims;
using System.Text;
using MDMS.Web.Models.Api;
using MDMS.Web.Resources;
using MDMS.Web.Services;
using MDMS.Web.Services.ApiClient;
using MDMS.Web.ViewModels.Shared;
using MDMS.Web.ViewModels.Zone;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Localization;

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
    private readonly IStringLocalizer<SharedResource> _localizer;

    public ZoneController(
        IDashboardApiClient dashboardApiClient,
        IMetersApiClient metersApiClient,
        ICustomersApiClient customersApiClient,
        ILogger<ZoneController> logger,
        IStringLocalizer<SharedResource> localizer)
    {
        _dashboardApiClient = dashboardApiClient;
        _metersApiClient = metersApiClient;
        _customersApiClient = customersApiClient;
        _logger = logger;
        _localizer = localizer;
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
            var table = await BuildMeterTableAsync(zoneId, page, pageSize, search, status, sortBy, sortDirection, cancellationToken);
            return View("~/Views/Zone/MeterManagement.cshtml", new ZoneMetersPageViewModel(Table: table));
        }
        catch (ApiClientException ex)
        {
            _logger.LogWarning(ex, "Failed to load meters for zone {ZoneId}.", zoneId);
            return View("~/Views/Zone/MeterManagement.cshtml", new ZoneMetersPageViewModel(
                Error: CreatePageError(ex.Message)));
        }
    }

    [HttpGet("meters/export")]
    public async Task<IActionResult> ExportMetersCsv(
        [FromQuery] string? search = null,
        [FromQuery] string? status = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetZoneId(out var zoneId)) return Forbid();
        var normalizedStatus = NormalizeMeterStatus(status);
        if (normalizedStatus is null && !string.IsNullOrWhiteSpace(status))
            return BadRequest("Meter status filter must be Active or Deactivated.");

        try
        {
            var meters = await _metersApiClient.ExportMetersAsync(
                new MeterQueryRequest(
                    ZoneId: zoneId,
                    Search: search,
                    Status: normalizedStatus,
                    SortBy: NormalizeMeterSort(sortBy),
                    SortDirection: string.Equals(sortDirection, "desc", StringComparison.OrdinalIgnoreCase) ? "desc" : "asc"),
                cancellationToken);

            var csv = new StringBuilder("meterNumber,ownerName,status,lastReading,lastReadingAtUtc,installedDate,tariffCategory,address\r\n");
            foreach (var meter in meters)
            {
                csv.AppendJoin(',', new[]
                {
                    CsvEscape(meter.MeterNumber), CsvEscape(meter.OwnerName), CsvEscape(meter.Status),
                    CsvEscape(meter.LastReading.ToString(CultureInfo.InvariantCulture)),
                    CsvEscape(meter.LastReadingAtUtc?.ToString("O", CultureInfo.InvariantCulture) ?? string.Empty),
                    CsvEscape(meter.InstalledDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                    CsvEscape(meter.TariffCategory), CsvEscape(meter.Address)
                });
                csv.Append("\r\n");
            }

            return File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray(), "text/csv; charset=utf-8", "zone-meters.csv");
        }
        catch (ApiClientException ex)
        {
            _logger.LogWarning(ex, "Failed to export meters for zone {ZoneId}.", zoneId);
            TempData["ZoneErrorMessage"] = ex.Message;
            return RedirectToAction(nameof(Meters));
        }
    }

    [HttpPost("meters/bulk-deactivate")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BulkDeactivateMeters(
        [FromForm] Guid[] selectedIds,
        [FromForm] string? search,
        [FromForm(Name = "status")] string? status,
        [FromForm] string? sort,
        [FromForm] string? direction,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetZoneId(out var zoneId)) return Forbid();
        var ids = selectedIds.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (ids.Length == 0)
        {
            TempData["ZoneErrorMessage"] = _localizer["Select at least one meter to deactivate."].Value;
            return RedirectToAction(nameof(Meters));
        }

        try
        {
            var selectedMeters = new List<MeterDetailsApiDto>(ids.Length);
            foreach (var id in ids)
            {
                var meter = await _metersApiClient.GetMeterByIdAsync(id, cancellationToken);
                if (meter is null || meter.ZoneId != zoneId) return NotFound();
                selectedMeters.Add(meter);
            }

            var result = await _metersApiClient.BulkDeactivateMetersAsync(ids, cancellationToken);
            var updatedIds = result.UpdatedIds.ToHashSet();
            var outcomes = selectedMeters.Select(meter => new BulkMeterOutcomeViewModel(
                meter.Id,
                meter.MeterNumber,
                updatedIds.Contains(meter.Id) ? "Deactivated" : "Skipped (already deactivated)",
                updatedIds.Contains(meter.Id))).ToArray();

            var table = await BuildMeterTableAsync(
                zoneId, 1, DefaultPageSize, search, NormalizeMeterStatus(status), NormalizeMeterSort(sort),
                string.Equals(direction, "desc", StringComparison.OrdinalIgnoreCase) ? "desc" : "asc", cancellationToken);
            return View("~/Views/Zone/MeterManagement.cshtml", new ZoneMetersPageViewModel(Table: table, BulkOutcomes: outcomes));
        }
        catch (ApiClientException ex)
        {
            _logger.LogWarning(ex, "Bulk meter deactivation failed for zone {ZoneId}.", zoneId);
            try
            {
                var table = await BuildMeterTableAsync(
                    zoneId, 1, DefaultPageSize, search, NormalizeMeterStatus(status), NormalizeMeterSort(sort),
                    string.Equals(direction, "desc", StringComparison.OrdinalIgnoreCase) ? "desc" : "asc", cancellationToken);
                return View("~/Views/Zone/MeterManagement.cshtml", new ZoneMetersPageViewModel(Table: table, BulkError: ex.Message));
            }
            catch (ApiClientException loadException)
            {
                return View("~/Views/Zone/MeterManagement.cshtml", new ZoneMetersPageViewModel(Error: CreatePageError(loadException.Message), BulkError: ex.Message));
            }
        }
    }

    [HttpPost("meters/import/preview")]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(5_000_000)]
    public async Task<IActionResult> PreviewMeterCsv(IFormFile? file, CancellationToken cancellationToken = default)
    {
        if (!TryGetZoneId(out var zoneId)) return Forbid();
        var emptyInput = new MeterCsvImportInput { FileName = file?.FileName ?? string.Empty };
        if (file is null || file.Length == 0 || !Path.GetExtension(file.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase))
        {
            return await RenderMeterImportAsync(zoneId, new MeterCsvImportPanelViewModel(emptyInput,
                [new(1, "file", "Choose a non-empty .csv file.")], CanImport: false), cancellationToken);
        }

        if (file.Length > 5_000_000)
        {
            return await RenderMeterImportAsync(zoneId, new MeterCsvImportPanelViewModel(emptyInput,
                [new(1, "file", "CSV files must be 5 MB or smaller.")], CanImport: false), cancellationToken);
        }

        using var reader = new StreamReader(file.OpenReadStream(), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        var parsed = CsvFileParser.Parse(await reader.ReadToEndAsync(cancellationToken));
        var parseErrors = parsed.Errors.Select(error => new CsvImportRowErrorViewModel(error.RowNumber, "CSV", error.Message)).ToList();
        if (parsed.Records.Count == 0)
            parseErrors.Add(new(1, "CSV", "The CSV file must include a header and at least one data row."));

        var input = new MeterCsvImportInput { FileName = Path.GetFileName(file.FileName) };
        if (parsed.Records.Count > 0)
        {
            var header = BuildHeaderMap(parsed.Records[0].Fields);
            var requiredHeaders = new[] { "meterNumber", "ownerId", "address", "installedDate" };
            foreach (var required in requiredHeaders.Where(name => !header.ContainsKey(name)))
                parseErrors.Add(new(1, required, _localizer["Required CSV header '{0}' is missing.", required].Value));

            if (requiredHeaders.All(header.ContainsKey))
            {
                foreach (var record in parsed.Records.Skip(1))
                {
                    if (record.Fields.Count != parsed.Records[0].Fields.Count)
                    {
                        parseErrors.Add(new(record.RowNumber, "CSV", "The row has a different number of fields than the header."));
                        input.Rows.Add(new MeterCsvImportRowInput());
                        continue;
                    }

                    string? Value(string column) => header.TryGetValue(column, out var position) ? record.Fields[position].Trim() : null;
                    input.Rows.Add(new MeterCsvImportRowInput
                    {
                        MeterNumber = Value("meterNumber"), OwnerId = Value("ownerId"), Address = Value("address"),
                        InstalledDate = Value("installedDate"), TariffCategory = Value("tariffCategory"),
                        LastReading = Value("lastReading"), Status = Value("status")
                    });
                }
            }
        }

        if (input.Rows.Count == 0 && parseErrors.Count == 0)
            parseErrors.Add(new(2, "CSV", "Add at least one data row after the header."));

        if (parseErrors.Count == 0)
        {
            try
            {
                var validation = await _metersApiClient.ValidateCsvImportAsync(new(input.Rows.Select(ToMeterCsvRow).ToArray()), cancellationToken);
                parseErrors.AddRange(validation.Errors.Select(error => new CsvImportRowErrorViewModel(error.Row, error.Column, error.Message)));
            }
            catch (ApiClientException ex)
            {
                parseErrors.Add(new(1, "API", ex.Message));
            }
        }

        return await RenderMeterImportAsync(zoneId,
            new MeterCsvImportPanelViewModel(input, parseErrors, CanImport: input.Rows.Count > 0 && !parsed.Errors.Any()), cancellationToken);
    }

    [HttpPost("meters/import/csv")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ImportMeterCsv(
        [Bind(Prefix = "MeterImport")] MeterCsvImportInput input,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetZoneId(out var zoneId)) return Forbid();
        try
        {
            var result = await _metersApiClient.ImportCsvAsync(new(input.Rows.Select(ToMeterCsvRow).ToArray()), cancellationToken);
            TempData["ZoneSuccessMessage"] = _localizer["CSV import complete: {0} imported, {1} skipped.", result.ImportedCount, result.SkippedCount].Value;
            return RedirectToAction(nameof(Meters));
        }
        catch (ApiClientException ex)
        {
            _logger.LogWarning(ex, "Meter CSV import failed for zone {ZoneId}.", zoneId);
            return await RenderMeterImportAsync(zoneId,
                new MeterCsvImportPanelViewModel(input, [new(1, "API", ex.Message)], CanImport: input.Rows.Count > 0), cancellationToken);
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
            ModelState.AddModelError("Form.OwnerId", _localizer["Selected customer does not belong to your assigned zone."]);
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

            TempData["ZoneSuccessMessage"] = _localizer["Meter {0} was created.", form.MeterNumber.Trim()].Value;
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

            await _metersApiClient.SetMeterStatusAsync(id, new SetMeterStatusApiRequest(requestedStatus, meter.ConcurrencyToken), cancellationToken);
            TempData["ZoneSuccessMessage"] = _localizer["Meter {0} is now {1}.", meter.MeterNumber, _localizer[requestedStatus].Value].Value;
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
            var meterTask = _metersApiClient.GetMeterByIdAsync(id, cancellationToken);
            var ownersTask = LoadZoneOwnerOptionsAsync(zoneId, cancellationToken);
            await Task.WhenAll(meterTask, ownersTask);
            var meter = await meterTask;
            if (meter is null || meter.ZoneId != zoneId) return NotFound();

            var owners = await ownersTask;
            var form = new EditMeterInput
            {
                MeterNumber = meter.MeterNumber,
                OwnerId = meter.OwnerId,
                Address = meter.Address,
                InstalledDate = meter.InstalledDate,
                TariffCategory = meter.TariffCategory,
                LastReading = meter.LastReading,
                ConcurrencyToken = meter.ConcurrencyToken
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
            var meterTask = _metersApiClient.GetMeterByIdAsync(id, cancellationToken);
            var ownersTask = LoadZoneOwnerOptionsAsync(zoneId, cancellationToken);
            await Task.WhenAll(meterTask, ownersTask);
            var meter = await meterTask;
            if (meter is null || meter.ZoneId != zoneId) return NotFound();
            owners = await ownersTask;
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
            ModelState.AddModelError("Form.OwnerId", _localizer["Select a customer assigned to your zone."]);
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
                    form.LastReading,
                    form.ConcurrencyToken),
                cancellationToken);

            TempData["ZoneSuccessMessage"] = _localizer["Meter {0} was updated.", form.MeterNumber.Trim()].Value;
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
            var table = await BuildCustomerTableAsync(zoneId, page, pageSize, search, status, sortBy, sortDirection, cancellationToken);
            return View("~/Views/Zone/UserManagement.cshtml", new ZoneUsersPageViewModel(Table: table));
        }
        catch (ApiClientException ex)
        {
            _logger.LogWarning(ex, "Failed to load customers for zone {ZoneId}.", zoneId);
            return View("~/Views/Zone/UserManagement.cshtml", new ZoneUsersPageViewModel(
                Error: CreatePageError(ex.Message)));
        }
    }

    [HttpPost("users/import/preview")]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(5_000_000)]
    public async Task<IActionResult> PreviewCustomerCsv(IFormFile? file, CancellationToken cancellationToken = default)
    {
        if (!TryGetZoneId(out var zoneId)) return Forbid();
        var emptyInput = new CustomerCsvImportInput { FileName = file?.FileName ?? string.Empty };
        if (file is null || file.Length == 0 || !Path.GetExtension(file.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase))
        {
            return await RenderCustomerImportAsync(zoneId, new CustomerCsvImportPanelViewModel(emptyInput,
                [new(1, "file", "Choose a non-empty .csv file.")], CanImport: false), cancellationToken);
        }

        if (file.Length > 5_000_000)
        {
            return await RenderCustomerImportAsync(zoneId, new CustomerCsvImportPanelViewModel(emptyInput,
                [new(1, "file", "CSV files must be 5 MB or smaller.")], CanImport: false), cancellationToken);
        }

        using var reader = new StreamReader(file.OpenReadStream(), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        var parsed = CsvFileParser.Parse(await reader.ReadToEndAsync(cancellationToken));
        var errors = parsed.Errors.Select(error => new CsvImportRowErrorViewModel(error.RowNumber, "CSV", error.Message)).ToList();
        if (parsed.Records.Count == 0)
            errors.Add(new(1, "CSV", "The CSV file must include a header and at least one data row."));

        var input = new CustomerCsvImportInput { FileName = Path.GetFileName(file.FileName) };
        if (parsed.Records.Count > 0)
        {
            var header = BuildHeaderMap(parsed.Records[0].Fields);
            foreach (var required in new[] { "name", "email" }.Where(name => !header.ContainsKey(name)))
                errors.Add(new(1, required, _localizer["Required CSV header '{0}' is missing.", required].Value));

            if (header.ContainsKey("name") && header.ContainsKey("email"))
            {
                foreach (var record in parsed.Records.Skip(1))
                {
                    if (record.Fields.Count != parsed.Records[0].Fields.Count)
                    {
                        errors.Add(new(record.RowNumber, "CSV", "The row has a different number of fields than the header."));
                        input.Rows.Add(new CustomerCsvImportRowInput());
                        continue;
                    }

                    string? Value(string column) => header.TryGetValue(column, out var position) ? record.Fields[position].Trim() : null;
                    input.Rows.Add(new CustomerCsvImportRowInput { Name = Value("name"), Email = Value("email"), Phone = Value("phone") });
                }
            }
        }

        if (input.Rows.Count == 0 && errors.Count == 0)
            errors.Add(new(2, "CSV", "Add at least one data row after the header."));

        if (errors.Count == 0)
        {
            try
            {
                var validation = await _customersApiClient.ValidateCsvImportAsync(new(input.Rows.Select(ToCustomerCsvRow).ToArray()), cancellationToken);
                errors.AddRange(validation.Errors.Select(error => new CsvImportRowErrorViewModel(error.Row, error.Column, error.Message)));
            }
            catch (ApiClientException ex)
            {
                errors.Add(new(1, "API", ex.Message));
            }
        }

        return await RenderCustomerImportAsync(zoneId,
            new CustomerCsvImportPanelViewModel(input, errors, CanImport: input.Rows.Count > 0 && !parsed.Errors.Any()), cancellationToken);
    }

    [HttpPost("users/import/csv")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ImportCustomerCsv(
        [Bind(Prefix = "CustomerImport")] CustomerCsvImportInput input,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetZoneId(out var zoneId)) return Forbid();
        try
        {
            var result = await _customersApiClient.ImportCsvAsync(new(input.Rows.Select(ToCustomerCsvRow).ToArray()), cancellationToken);
            TempData["ZoneSuccessMessage"] = _localizer["CSV import complete: {0} imported, {1} skipped.", result.ImportedCount, result.SkippedCount].Value;
            return RedirectToAction(nameof(Users));
        }
        catch (ApiClientException ex)
        {
            _logger.LogWarning(ex, "Customer CSV import failed for zone {ZoneId}.", zoneId);
            return await RenderCustomerImportAsync(zoneId,
                new CustomerCsvImportPanelViewModel(input, [new(1, "API", ex.Message)], CanImport: input.Rows.Count > 0), cancellationToken);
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
            var customer = await _customersApiClient.CreateCustomerAsync(
                new CreateCustomerApiRequest(form.Name.Trim(), form.Email.Trim(), form.Phone?.Trim()),
                cancellationToken);

            if (form.AddMeter)
            {
                await _metersApiClient.CreateMeterAsync(
                    new CreateMeterApiRequest(
                        form.MeterNumber!.Trim(), customer.Id, zoneId, form.MeterAddress!.Trim(),
                        form.MeterInstalledDate!.Value, form.MeterTariffCategory,
                        form.MeterInitialReading!.Value, "Active"),
                    cancellationToken);
            }

            TempData["ZoneSuccessMessage"] = _localizer["Customer {0} was created.", form.Name.Trim()].Value;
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
                new CustomerFormInput { Name = customer.Name, Email = customer.Email, Phone = customer.Phone, ConcurrencyToken = customer.ConcurrencyToken },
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
                new UpdateCustomerApiRequest(form.Name.Trim(), form.Email.Trim(), form.Phone?.Trim(), form.ConcurrencyToken),
                cancellationToken);
            TempData["ZoneSuccessMessage"] = _localizer["Customer {0} was updated.", form.Name.Trim()].Value;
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

            await _customersApiClient.SetCustomerStatusAsync(id, new SetCustomerStatusApiRequest(requestedStatus, customer.ConcurrencyToken), cancellationToken);
            TempData["ZoneSuccessMessage"] = _localizer["Customer {0} is now {1}.", customer.Name, _localizer[requestedStatus].Value].Value;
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

    private async Task<IActionResult> RenderMeterImportAsync(
        Guid zoneId,
        MeterCsvImportPanelViewModel importPanel,
        CancellationToken cancellationToken)
    {
        try
        {
            var table = await BuildMeterTableAsync(zoneId, 1, DefaultPageSize, null, null, "meterNumber", "asc", cancellationToken);
            return View("~/Views/Zone/MeterManagement.cshtml", new ZoneMetersPageViewModel(Table: table, MeterImport: importPanel));
        }
        catch (ApiClientException ex)
        {
            _logger.LogWarning(ex, "Failed to refresh meters after CSV preview for zone {ZoneId}.", zoneId);
            return View("~/Views/Zone/MeterManagement.cshtml", new ZoneMetersPageViewModel(
                Error: CreatePageError(ex.Message), MeterImport: importPanel));
        }
    }

    private async Task<IActionResult> RenderCustomerImportAsync(
        Guid zoneId,
        CustomerCsvImportPanelViewModel importPanel,
        CancellationToken cancellationToken)
    {
        try
        {
            var table = await BuildCustomerTableAsync(zoneId, 1, DefaultPageSize, null, null, "name", "asc", cancellationToken);
            return View("~/Views/Zone/UserManagement.cshtml", new ZoneUsersPageViewModel(Table: table, CustomerImport: importPanel));
        }
        catch (ApiClientException ex)
        {
            _logger.LogWarning(ex, "Failed to refresh customers after CSV preview for zone {ZoneId}.", zoneId);
            return View("~/Views/Zone/UserManagement.cshtml", new ZoneUsersPageViewModel(
                Error: CreatePageError(ex.Message), CustomerImport: importPanel));
        }
    }

    private async Task<DataTableViewModel> BuildMeterTableAsync(
        Guid zoneId,
        int page,
        int pageSize,
        string? search,
        string? status,
        string sortBy,
        string sortDirection,
        CancellationToken cancellationToken)
    {
        var meters = await _metersApiClient.GetMetersAsync(
            new MeterQueryRequest(zoneId, null, page, pageSize, search, status, null, sortBy, sortDirection),
            cancellationToken);

        var rows = meters.Items.Select(meter =>
        {
            var isActive = string.Equals(meter.Status, "Active", StringComparison.OrdinalIgnoreCase);
            var toggleLabel = isActive ? "Deactivate" : "Activate";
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
                            isActive ? "btn-sm btn-outline-danger" : "btn-sm btn-outline-success",
                            new ModalViewModel(
                                $"toggle-meter-{keyToken}",
                                _localizer["{0} {1}", _localizer[toggleLabel].Value, meter.MeterNumber].Value,
                                _localizer["Change the status of meter {0} to {1}?", meter.MeterNumber, _localizer[isActive ? "Deactivated" : "Active"].Value].Value,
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

        return new DataTableViewModel(
            "/zone/meters",
            [new("meterNumber", "Meter ID"), new("ownerName", "Owner"), new("status", "Status"), new("lastReading", "Last reading")],
            rows,
            new PaginationViewModel("/zone/meters", meters.Page, meters.PageSize, meters.TotalCount,
                search, sortBy, sortDirection, new Dictionary<string, string> { ["status"] = status ?? string.Empty }),
            [new DataTableFilterViewModel("status", "Status", status, [
                new(string.Empty, "All statuses"), new("Active", "Active"), new("Deactivated", "Deactivated")])],
            EmptyMessage: "No meters in this zone match the current search or filter.",
            ShowApplyButton: false,
            EnableSelection: rows.Length > 0,
            SelectionFormId: "bulk-deactivate-form");
    }

    private async Task<DataTableViewModel> BuildCustomerTableAsync(
        Guid zoneId,
        int page,
        int pageSize,
        string? search,
        string? status,
        string sortBy,
        string sortDirection,
        CancellationToken cancellationToken)
    {
        var customers = await _customersApiClient.GetCustomersAsync(
            new CustomerQueryRequest(zoneId, page, pageSize, search, status, sortBy, sortDirection), cancellationToken);
        var rows = customers.Items.Select(customer =>
        {
            var isActive = string.Equals(customer.Status, "Active", StringComparison.OrdinalIgnoreCase);
            var toggleLabel = isActive ? "Deactivate" : "Activate";
            return new DataTableRowViewModel(
                customer.Id.ToString("D"),
                new Dictionary<string, string>
                {
                    ["code"] = customer.Code, ["name"] = customer.Name, ["email"] = customer.Email,
                    ["phone"] = string.IsNullOrWhiteSpace(customer.Phone) ? "—" : customer.Phone,
                    ["meterCount"] = customer.MeterCount.ToString(CultureInfo.InvariantCulture), ["status"] = customer.Status
                },
                [
                    new DataTableActionViewModel("View", $"/zone/users/{customer.Id:D}", "btn btn-sm btn-outline-primary"),
                    new DataTableActionViewModel("Edit", $"/zone/users/{customer.Id:D}/edit", "btn btn-sm btn-outline-secondary"),
                    new DataTableActionViewModel(toggleLabel, "#", ConfirmDialog: new ConfirmDialogViewModel(
                        toggleLabel,
                        isActive ? "btn-sm btn-outline-danger" : "btn-sm btn-outline-success",
                        new ModalViewModel($"toggle-customer-{customer.Id:N}",
                            _localizer["{0} {1}?", _localizer[toggleLabel].Value, customer.Name].Value,
                            _localizer["Change {0}'s account status to {1}?", customer.Name, _localizer[isActive ? "Deactivated" : "Active"].Value].Value, "Cancel", toggleLabel,
                            FormAction: $"/zone/users/{customer.Id:D}/status", FormFieldName: "Status",
                            FormFieldValue: isActive ? "Deactivated" : "Active",
                            ConfirmButtonCssClass: isActive ? "btn-danger" : "btn-success")))
                ],
                new Dictionary<string, StatusBadgeViewModel>
                {
                    ["status"] = new(isActive ? StatusBadgeKind.Active : StatusBadgeKind.Deactivated, customer.Status)
                });
        }).ToArray();

        return new DataTableViewModel(
            "/zone/users",
            [new("code", "ID"), new("name", "Name"), new("email", "Email"), new("phone", "Phone", Sortable: false),
                new("meterCount", "Meters", Sortable: false), new("status", "Status")],
            rows,
            new PaginationViewModel("/zone/users", customers.Page, customers.PageSize, customers.TotalCount,
                search, sortBy, sortDirection, new Dictionary<string, string> { ["status"] = status ?? string.Empty }),
            [new DataTableFilterViewModel("status", "Status", status, [
                new(string.Empty, "All statuses"), new("Active", "Active"), new("Deactivated", "Deactivated")])],
            EmptyMessage: "No customers in this zone match the current search or filter.");
    }

    private static Dictionary<string, int> BuildHeaderMap(IReadOnlyList<string> headers)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < headers.Count; index++)
        {
            var name = headers[index].Trim().TrimStart('\uFEFF');
            if (name.Length > 0 && !map.ContainsKey(name)) map[name] = index;
        }
        return map;
    }

    private static MeterCsvRowApiDto ToMeterCsvRow(MeterCsvImportRowInput row) =>
        new(row.MeterNumber, row.OwnerId, row.Address, row.InstalledDate, row.TariffCategory, row.LastReading, row.Status);

    private static CustomerCsvRowApiDto ToCustomerCsvRow(CustomerCsvImportRowInput row) =>
        new(row.Name, row.Email, row.Phone);

    private static string CsvEscape(string value)
    {
        var sanitized = value.TrimStart() is { Length: > 0 } trimmed && trimmed[0] is '=' or '+' or '-' or '@' or '\t' or '\r'
            ? $"'{value}"
            : value;
        return $"\"{sanitized.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }

    private async Task<IReadOnlyList<SelectOptionViewModel>> LoadZoneOwnerOptionsAsync(
        Guid zoneId,
        CancellationToken cancellationToken)
    {
        const int pageSize = 100;
        var firstPage = await _customersApiClient.GetCustomersAsync(
            new CustomerQueryRequest(zoneId, 1, pageSize, Status: "Active", SortBy: "name", SortDirection: "asc"),
            cancellationToken);
        var customers = firstPage.Items.ToList();
        for (var page = 2; page <= firstPage.TotalPages; page++)
        {
            var nextPage = await _customersApiClient.GetCustomersAsync(
                new CustomerQueryRequest(zoneId, page, pageSize, Status: "Active", SortBy: "name", SortDirection: "asc"),
                cancellationToken);
            customers.AddRange(nextPage.Items);
        }

        return customers
            .Select(c => new SelectOptionViewModel(c.Id.ToString("D"), $"{c.Name} ({c.Code})"))
            .ToArray();
    }

    private ErrorStateViewModel CreatePageError(string message) =>
        new(message, "Unable to load zone data",
            [new("Retry", $"{Request.Path}{Request.QueryString}", "btn-outline-primary")]);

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
