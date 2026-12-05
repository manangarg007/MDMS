using MDMS.Web.Services.ApiClient;
using MDMS.Web.ViewModels.Enterprise;
using MDMS.Web.ViewModels.Shared;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace MDMS.Web.Controllers;

[Route("enterprise")]
[Authorize(Roles = "EnterpriseAdmin")]
public sealed partial class EnterpriseController : Controller
{
    private readonly IZonesApiClient _zonesApiClient;
    private readonly IDashboardApiClient _dashboardApiClient;
    private readonly IEnterpriseOperationsApiClient _enterpriseApiClient;
    private readonly IZoneOperationsApiClient _zoneOperationsApiClient;

    public EnterpriseController(
        IZonesApiClient zonesApiClient,
        IDashboardApiClient dashboardApiClient,
        IEnterpriseOperationsApiClient enterpriseApiClient,
        IZoneOperationsApiClient zoneOperationsApiClient)
    {
        _zonesApiClient = zonesApiClient;
        _dashboardApiClient = dashboardApiClient;
        _enterpriseApiClient = enterpriseApiClient;
        _zoneOperationsApiClient = zoneOperationsApiClient;
    }

    [HttpGet("dashboard")]
    public Task<IActionResult> Dashboard(int? year = null, CancellationToken cancellationToken = default) =>
        LoadDashboardAsync(year, cancellationToken);

    [HttpGet("zones")]
    public async Task<IActionResult> Zones(
        int page = 1,
        int pageSize = 10,
        string? search = null,
        string? status = null,
        string? sort = null,
        string? dir = "asc",
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var selectedStatus = Request.Query["filters[status]"].FirstOrDefault() ?? status;
        var sortBy = sort ?? Request.Query["sortBy"].FirstOrDefault() ?? "code";
        var sortDirection = dir ?? Request.Query["sortDirection"].FirstOrDefault() ?? "asc";
        var filters = string.IsNullOrWhiteSpace(selectedStatus)
            ? new Dictionary<string, string>()
            : new Dictionary<string, string> { ["status"] = selectedStatus };

        var result = await _zonesApiClient.GetZonesAsync(
            page,
            pageSize,
            search,
            selectedStatus,
            sortBy,
            sortDirection,
            cancellationToken);

        if (!result.Success || result.Value is null)
        {
            var retryUrl = Request.Path + Request.QueryString;
            var error = new ErrorStateViewModel(
                result.Message ?? "The zones could not be loaded. Try again.",
                "Unable to load zones",
                [new ErrorStateActionViewModel("Retry", retryUrl, "btn-outline-primary")]);
            return View("~/Views/Enterprise/Zones.cshtml", new ZonesPageViewModel(ZonesPageState.Error, Error: error));
        }

        var pageEnvelope = result.Value;
        var zones = pageEnvelope.Items;
        if (zones.Count == 0)
        {
            return View("~/Views/Enterprise/Zones.cshtml", new ZonesPageViewModel(ZonesPageState.Empty));
        }

        var pagination = new PaginationViewModel(
            "/enterprise/zones",
            pageEnvelope.Page,
            pageEnvelope.PageSize,
            pageEnvelope.TotalCount,
            search,
            sortBy,
            sortDirection,
            filters);
        var table = new DataTableViewModel(
            "/enterprise/zones",
            [
                new DataTableColumnViewModel("code", "Zone ID"),
                new DataTableColumnViewModel("name", "Zone Name"),
                new DataTableColumnViewModel("adminName", "Assigned Admin", Sortable: false),
                new DataTableColumnViewModel("totalMeters", "Total Meters"),
                new DataTableColumnViewModel("status", "Status")
            ],
            zones.Select(ZoneViewModel.FromDto).Select(zone => zone.ToDataTableRow()).ToArray(),
            pagination,
            [
                new DataTableFilterViewModel("status", "Status", selectedStatus,
                [
                    new FilterOptionViewModel("", "All statuses"),
                    new FilterOptionViewModel("Active", "Active"),
                    new FilterOptionViewModel("Deactivated", "Deactivated")
                ])
            ]);

        return View("~/Views/Enterprise/Zones.cshtml", new ZonesPageViewModel(ZonesPageState.Ready, table));
    }

    [HttpGet("zones/{id:guid}")]
    public Task<IActionResult> ZoneDetails(Guid id, string? tab = null, CancellationToken cancellationToken = default) =>
        LoadZoneDetailsAsync(id, tab, cancellationToken);

    [HttpGet("zones/add")]
    public Task<IActionResult> AddZone(CancellationToken cancellationToken = default) =>
        LoadZoneFormAsync(new ZoneFormInput(), "Add Zone", "/enterprise/zones/add", cancellationToken);

    [HttpPost("zones/add")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> AddZone([Bind(Prefix = "Form")] ZoneFormInput form, CancellationToken cancellationToken = default) =>
        SubmitZoneFormAsync(form, "Add Zone", "/enterprise/zones/add", cancellationToken);

    [HttpGet("zones/{id:guid}/edit")]
    public Task<IActionResult> EditZone(Guid id, CancellationToken cancellationToken = default) =>
        LoadZoneEditFormAsync(id, cancellationToken);

    [HttpPost("zones/{id:guid}/edit")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> EditZone(Guid id, [Bind(Prefix = "Form")] ZoneFormInput form, CancellationToken cancellationToken = default) =>
        SubmitZoneFormAsync(form, "Edit Zone", $"/enterprise/zones/{id:D}/edit", cancellationToken);

    [HttpGet("meter-management")]
    [HttpGet("meters")]
    public Task<IActionResult> MeterManagement(CancellationToken cancellationToken = default) =>
        LoadEnterpriseMetersAsync(cancellationToken);

    [HttpGet("user-role-management")]
    public Task<IActionResult> UserRoleManagement(CancellationToken cancellationToken = default) =>
        LoadEnterpriseUsersAsync(cancellationToken);

    [HttpGet("reports-analytics")]
    [HttpGet("reports")]
    public Task<IActionResult> ReportsAnalytics(CancellationToken cancellationToken = default) =>
        LoadEnterpriseReportsAsync(cancellationToken);

    [HttpGet("alerts")]
    public Task<IActionResult> Alerts(CancellationToken cancellationToken = default) =>
        LoadEnterpriseAlertsAsync(cancellationToken);

    [HttpGet("audit-logs")]
    public Task<IActionResult> AuditLogs(CancellationToken cancellationToken = default) =>
        LoadEnterpriseAuditLogsAsync(cancellationToken);

    [HttpGet("settings")]
    public Task<IActionResult> Settings(CancellationToken cancellationToken = default) =>
        LoadEnterpriseSettingsAsync(cancellationToken);
}
