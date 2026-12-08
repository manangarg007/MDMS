using System.Globalization;
using System.Security.Claims;
using MDMS.Web.Models.Api;
using MDMS.Web.Services.ApiClient;
using MDMS.Web.ViewModels.Billing;
using MDMS.Web.ViewModels.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.Web.Controllers;

[Route("billing")]
[Authorize(Roles = "ZoneAdmin,EnterpriseAdmin")]
public sealed class BillingController : Controller
{
    private const int DefaultPageSize = 10;
    private const int MeterOptionsPageSize = 100;

    private readonly IBillsApiClient _billsApiClient;
    private readonly IMetersApiClient _metersApiClient;
    private readonly ILogger<BillingController> _logger;

    public BillingController(
        IBillsApiClient billsApiClient,
        IMetersApiClient metersApiClient,
        ILogger<BillingController> logger)
    {
        _billsApiClient = billsApiClient;
        _metersApiClient = metersApiClient;
        _logger = logger;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(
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
        var normalizedStatus = NormalizeBillStatus(status);
        if (normalizedStatus is null && !string.IsNullOrWhiteSpace(Request.Query["filters[status]"]))
        {
            return BadRequest("Bill status filter must be Pending, Unpaid, Paid, or Overdue.");
        }

        if (!TryGetScope(out var isEnterpriseAdmin, out var zoneId))
        {
            return View("~/Views/Billing/Index.cshtml", new BillingManagementPageViewModel(
                new GenerateBillInput(),
                [],
                Error: CreatePageError("Your authenticated role or zone scope could not be verified. Please sign in again.", "/billing")));
        }

        var sortBy = NormalizeBillSort(sort);
        var sortDirection = string.Equals(direction, "asc", StringComparison.OrdinalIgnoreCase) ? "asc" : "desc";

        var viewModel = await BuildManagementViewModelAsync(
            new GenerateBillInput(),
            isEnterpriseAdmin ? null : zoneId,
            page,
            pageSize,
            normalizedStatus,
            search,
            sortBy,
            sortDirection,
            TempData["BillingSuccessMessage"] as string,
            actionError: null,
            cancellationToken);

        return View("~/Views/Billing/Index.cshtml", viewModel);
    }

    [HttpPost("generate")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Generate(
        [Bind(Prefix = "Form")] GenerateBillInput form,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetScope(out var isEnterpriseAdmin, out var zoneId))
        {
            return Forbid();
        }

        var scopedZoneId = isEnterpriseAdmin ? (Guid?)null : zoneId;

        if (!ModelState.IsValid || !form.MeterId.HasValue || form.MeterId.Value == Guid.Empty)
        {
            if (!form.MeterId.HasValue || form.MeterId.Value == Guid.Empty)
            {
                ModelState.AddModelError("Form.MeterId", "Select a meter.");
            }

            var invalidModel = await BuildManagementViewModelAsync(
                form, scopedZoneId, 1, DefaultPageSize, null, null, "billingMonth", "desc",
                successMessage: null, actionError: "Please correct the highlighted bill generation fields.", cancellationToken);
            return View("~/Views/Billing/Index.cshtml", invalidModel);
        }

        var request = new GenerateBillApiRequest(form.MeterId.Value, form.BillingMonth.Trim());
        var result = await _billsApiClient.GenerateBillAsync(request, cancellationToken);

        if (result.Problem?.Status == StatusCodes.Status401Unauthorized)
        {
            return Challenge();
        }

        if (result.Problem?.Status == StatusCodes.Status403Forbidden)
        {
            return Forbid();
        }

        if (!result.Success || result.Value is null)
        {
            ApplyProblemErrors(result);
            var errorModel = await BuildManagementViewModelAsync(
                form, scopedZoneId, 1, DefaultPageSize, null, null, "billingMonth", "desc",
                successMessage: null,
                actionError: result.Message ?? "The bill could not be generated.",
                cancellationToken);
            return View("~/Views/Billing/Index.cshtml", errorModel);
        }

        var created = result.Value;
        TempData["BillingSuccessMessage"] =
            $"Generated bill {created.Code} for meter {created.MeterNumber} ({created.BillingMonth}): " +
            $"{created.Units:N2} kWh, total {created.Amount.ToString("C", CultureInfo.GetCultureInfo("en-IN"))}.";

        return RedirectToAction(nameof(Details), new { billId = created.Id });
    }

    [HttpGet("{billId:guid}")]
    public async Task<IActionResult> Details(Guid billId, CancellationToken cancellationToken = default)
    {
        if (billId == Guid.Empty)
        {
            return NotFound();
        }

        var result = await _billsApiClient.GetBillAsync(billId, cancellationToken);
        if (result.NotFound)
        {
            return NotFound();
        }

        if (result.Problem?.Status == StatusCodes.Status401Unauthorized)
        {
            return Challenge();
        }

        if (result.Problem?.Status == StatusCodes.Status403Forbidden)
        {
            return Forbid();
        }

        if (!result.Success || result.Value is null)
        {
            return View("~/Views/Billing/Details.cshtml", new BillingDetailsPageViewModel(
                Error: CreatePageError(result.Message ?? "Bill details could not be loaded.", $"/billing/{billId:D}")));
        }

        var bill = result.Value;
        var dailyRows = bill.DailyBreakdowns.Select(day => new DataTableRowViewModel(
            day.Id.ToString("D"),
            new Dictionary<string, string>
            {
                ["date"] = day.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                ["reading"] = day.Reading.ToString("N2", CultureInfo.CurrentCulture),
                ["consumption"] = day.Consumption.ToString("N2", CultureInfo.CurrentCulture),
                ["cost"] = day.Cost.ToString("C", CultureInfo.GetCultureInfo("en-IN"))
            })).ToArray();

        var dailyTable = new DataTableViewModel(
            $"/billing/{billId:D}",
            [
                new("date", "Date", Sortable: false),
                new("reading", "Reading", Sortable: false),
                new("consumption", "Consumption (kWh)", Sortable: false),
                new("cost", "Cost", Sortable: false)
            ],
            dailyRows,
            new PaginationViewModel(
                $"/billing/{billId:D}",
                1,
                Math.Max(1, dailyRows.Length),
                dailyRows.Length),
            EmptyMessage: "No daily breakdown is available for this bill.",
            EnableSearch: false);

        return View("~/Views/Billing/Details.cshtml", new BillingDetailsPageViewModel(bill, dailyTable));
    }

    [HttpGet("{billId:guid}/pdf")]
    public async Task<IActionResult> DownloadPdf(Guid billId, CancellationToken cancellationToken = default)
    {
        if (billId == Guid.Empty)
        {
            TempData["BillDownloadError"] = "Choose a valid bill to download.";
            return RedirectToAction(nameof(Index));
        }

        var result = await _billsApiClient.DownloadBillPdfAsync(billId, cancellationToken);
        if (result.NotFound) return NotFound();
        if (result.Problem?.Status == StatusCodes.Status401Unauthorized) return Challenge();
        if (result.Problem?.Status == StatusCodes.Status403Forbidden) return Forbid();
        if (!result.Success || result.Value is null)
        {
            TempData["BillDownloadError"] = result.Message ?? "The bill PDF could not be downloaded.";
            return RedirectToAction(nameof(Details), new { billId });
        }

        Response.RegisterForDispose(result.Value);
        return File(result.Value.Content, result.Value.ContentType, result.Value.FileName);
    }

    private async Task<BillingManagementPageViewModel> BuildManagementViewModelAsync(
        GenerateBillInput form,
        Guid? zoneId,
        int page,
        int pageSize,
        string? status,
        string? search,
        string sortBy,
        string sortDirection,
        string? successMessage,
        string? actionError,
        CancellationToken cancellationToken)
    {
        var tariffTask = _billsApiClient.GetActiveTariffAsync(cancellationToken);
        var billsTask = _billsApiClient.GetScopedBillsAsync(
            userId: null,
            zoneId: zoneId,
            meterId: null,
            page: page,
            pageSize: pageSize,
            status: status,
            billingMonth: null,
            search: search,
            sortBy: sortBy,
            sortDirection: sortDirection,
            cancellationToken: cancellationToken);
        var metersTask = LoadMeterOptionsAsync(zoneId, cancellationToken);

        await Task.WhenAll(tariffTask, billsTask, metersTask);

        var tariffResult = await tariffTask;
        var billsResult = await billsTask;
        var meterOptions = await metersTask;

        if (!billsResult.Success || billsResult.Value is null)
        {
            return new BillingManagementPageViewModel(
                form,
                meterOptions,
                tariffResult.Success ? tariffResult.Value : null,
                SuccessMessage: successMessage,
                ActionError: actionError,
                Error: CreatePageError(billsResult.Message ?? "Bills could not be loaded.", "/billing"));
        }

        var bills = billsResult.Value;
        var rows = bills.Items.Select(bill => new DataTableRowViewModel(
            bill.Id.ToString("D"),
            new Dictionary<string, string>
            {
                ["code"] = bill.Code,
                ["meterNumber"] = bill.MeterNumber,
                ["userName"] = bill.UserName,
                ["billingMonth"] = bill.BillingMonth,
                ["units"] = $"{bill.Units:N2} kWh",
                ["amount"] = bill.Amount.ToString("C", CultureInfo.GetCultureInfo("en-IN")),
                ["dueDate"] = bill.DueDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                ["status"] = bill.Status
            },
            [
                new DataTableActionViewModel("View", $"/billing/{bill.Id:D}", "btn btn-sm btn-outline-primary")
            ],
            new Dictionary<string, StatusBadgeViewModel>
            {
                ["status"] = new(GetBillStatusKind(bill.Status), bill.Status)
            })).ToArray();

        var table = new DataTableViewModel(
            "/billing",
            [
                new("code", "Bill Code"),
                new("meterNumber", "Meter", Sortable: false),
                new("userName", "Customer"),
                new("billingMonth", "Period"),
                new("units", "Consumption"),
                new("amount", "Amount"),
                new("dueDate", "Due Date"),
                new("status", "Status")
            ],
            rows,
            new PaginationViewModel(
                "/billing",
                bills.Page,
                bills.PageSize,
                bills.TotalCount,
                search,
                sortBy,
                sortDirection,
                new Dictionary<string, string> { ["status"] = status ?? string.Empty }),
            [
                new DataTableFilterViewModel("status", "Status", status, [
                    new(string.Empty, "All statuses"),
                    new("Pending", "Pending"),
                    new("Unpaid", "Unpaid"),
                    new("Paid", "Paid"),
                    new("Overdue", "Overdue")
                ])
            ],
            EmptyMessage: "No bills match the current search or status filter.");

        return new BillingManagementPageViewModel(
            form,
            meterOptions,
            tariffResult.Success ? tariffResult.Value : null,
            table,
            successMessage,
            actionError);
    }

    private async Task<IReadOnlyList<BillingMeterOptionViewModel>> LoadMeterOptionsAsync(
        Guid? zoneId,
        CancellationToken cancellationToken)
    {
        try
        {
            var page = await _metersApiClient.GetMetersAsync(
                new MeterQueryRequest(ZoneId: zoneId, Page: 1, PageSize: MeterOptionsPageSize, SortBy: "meterNumber", SortDirection: "asc"),
                cancellationToken);

            return page.Items
                .Select(m => new BillingMeterOptionViewModel(
                    m.Id,
                    $"{m.MeterNumber} — {m.OwnerName} ({m.ZoneName})"))
                .ToArray();
        }
        catch (ApiClientException ex)
        {
            _logger.LogWarning(ex, "Could not load meter options for billing form.");
            return [];
        }
    }

    private void ApplyProblemErrors(ApiResult<BillDetailsApiDto> result)
    {
        if (result.Problem is ValidationProblemDetails validation)
        {
            foreach (var entry in validation.Errors)
            {
                var key = entry.Key.Trim().ToLowerInvariant() switch
                {
                    "meterid" => "Form.MeterId",
                    "billingmonth" => "Form.BillingMonth",
                    _ => string.Empty
                };

                foreach (var message in entry.Value)
                {
                    ModelState.AddModelError(key, message);
                }
            }
        }
        else if (!string.IsNullOrWhiteSpace(result.Message))
        {
            ModelState.AddModelError(string.Empty, result.Message);
        }
    }

    private bool TryGetScope(out bool isEnterpriseAdmin, out Guid zoneId)
    {
        isEnterpriseAdmin = User.IsInRole("EnterpriseAdmin");
        if (isEnterpriseAdmin)
        {
            zoneId = Guid.Empty;
            return true;
        }

        return Guid.TryParse(User.FindFirstValue("zoneId"), out zoneId) && zoneId != Guid.Empty;
    }

    private static ErrorStateViewModel CreatePageError(string message, string retryUrl) =>
        new(message, "Unable to load billing data", [new("Retry", retryUrl, "btn-outline-primary")]);

    private static string? NormalizeBillStatus(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            return null;
        }

        return status.Trim().ToLowerInvariant() switch
        {
            "pending" => "Pending",
            "unpaid" => "Unpaid",
            "paid" => "Paid",
            "overdue" => "Overdue",
            _ => null
        };
    }

    private static string NormalizeBillSort(string? sort) =>
        sort?.Trim().ToLowerInvariant() switch
        {
            "code" => "code",
            "username" => "userName",
            "units" => "units",
            "amount" => "amount",
            "duedate" => "dueDate",
            "status" => "status",
            _ => "billingMonth"
        };

    private static StatusBadgeKind GetBillStatusKind(string status) =>
        status.ToLowerInvariant() switch
        {
            "paid" => StatusBadgeKind.Paid,
            "overdue" => StatusBadgeKind.Overdue,
            _ => StatusBadgeKind.Pending
        };
}
