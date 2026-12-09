using System.Globalization;
using MDMS.Web.Models.Api;
using MDMS.Web.Services.ApiClient;
using MDMS.Web.ViewModels.Alerts;
using MDMS.Web.ViewModels.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.Web.Controllers;

[Route("alerts")]
[Authorize(Roles = "EndUser,ZoneAdmin,EnterpriseAdmin")]
public sealed class AlertsController(IZoneOperationsApiClient apiClient) : Controller
{
    private const string AlertsPath = "/alerts";

    [HttpGet]
    public async Task<IActionResult> Index(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery(Name = "filters[status]")] string? status = null,
        [FromQuery(Name = "filters[severity]")] string? severity = null,
        CancellationToken cancellationToken = default)
    {
        // The API derives visibility from the authenticated user's claims.
        var result = await apiClient.GetAlertsAsync(null,
            new ZoneAlertsQuery(Math.Max(1, page), Math.Clamp(pageSize, 1, 100), Severity: severity, Status: status),
            cancellationToken);

        if (!result.Success || result.Value is null)
        {
            return View(new AlertsViewModel(Error: new ErrorStateViewModel(
                result.Message ?? "Alerts could not be loaded.",
                Actions: [new("Try again", Request.Path + Request.QueryString), new("Clear filters", AlertsPath)])));
        }

        var alerts = result.Value;
        var rows = alerts.Items.Select(alert => new DataTableRowViewModel(
            alert.Id.ToString("D"),
            new Dictionary<string, string>
            {
                ["meter"] = alert.MeterNumber ?? "—",
                ["consumption"] = alert.ConsumptionValue?.ToString(CultureInfo.CurrentCulture) ?? "—",
                ["threshold"] = alert.ThresholdValue?.ToString(CultureInfo.CurrentCulture) ?? "—",
                ["date"] = alert.CreatedAtUtc.ToLocalTime().ToString("g", CultureInfo.CurrentCulture),
                ["status"] = alert.Status,
                ["severity"] = alert.Severity
            },
            Actions: [new("Download PDF", $"/alerts/{alert.Id:D}/pdf", "btn btn-sm btn-outline-primary", IsDownload: true)])).ToArray();

        var table = new DataTableViewModel(
            AlertsPath,
            [
                new("meter", "Meter", Sortable: false),
                new("consumption", "Consumption", Sortable: false),
                new("threshold", "Threshold", Sortable: false),
                new("date", "Date", Sortable: false),
                new("status", "Status", Sortable: false),
                new("severity", "Severity", Sortable: false)
            ],
            rows,
            new PaginationViewModel(AlertsPath, alerts.Page, alerts.PageSize, alerts.TotalCount,
                Filters: new Dictionary<string, string>
                {
                    ["status"] = status ?? string.Empty,
                    ["severity"] = severity ?? string.Empty
                }),
            [
                new("status", "Status", status,
                    [new("", "All statuses"), new("Open", "Open"), new("Pending", "Pending"),
                        new("Acknowledged", "Acknowledged"), new("Resolved", "Resolved")]),
                new("severity", "Severity", severity,
                    [new("", "All severities"), new("Info", "Info"), new("Warning", "Warning"), new("Critical", "Critical")])
            ],
            EmptyMessage: "No alerts match the selected filters.",
            EnableSearch: false,
            EmptyTitle: "No alerts");

        return View(new AlertsViewModel(Table: table));
    }

    [HttpGet("{id:guid}/pdf")]
    public async Task<IActionResult> DownloadPdf(Guid id, CancellationToken cancellationToken)
    {
        var result = await apiClient.DownloadAlertPdfAsync(id, cancellationToken);
        if (result.NotFound) return NotFound();
        if (result.Problem?.Status == StatusCodes.Status401Unauthorized) return Challenge();
        if (result.Problem?.Status == StatusCodes.Status403Forbidden) return Forbid();
        if (!result.Success || result.Value is null)
            return View(nameof(Index), new AlertsViewModel(Error: new ErrorStateViewModel(
                result.Message ?? "The alert PDF could not be downloaded.",
                Actions: [new("Back to alerts", AlertsPath)])));

        Response.RegisterForDispose(result.Value);
        return File(result.Value.Content, result.Value.ContentType, result.Value.FileName);
    }
}
