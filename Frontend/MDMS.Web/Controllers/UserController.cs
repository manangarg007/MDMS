using System.Globalization;
using System.Security.Claims;
using MDMS.Web.Models.Api;
using MDMS.Web.Resources;
using MDMS.Web.Services.ApiClient;
using MDMS.Web.ViewModels.EndUser;
using MDMS.Web.ViewModels.Shared;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Localization;

namespace MDMS.Web.Controllers;

[Route("user")]
[Authorize(Roles = "EndUser")]
public sealed class UserController : Controller
{
    private const int DefaultPageSize = 10;
    private const int MeterReadingPageSize = 100;
    private readonly IDashboardApiClient _dashboardApiClient;
    private readonly IBillsApiClient _billsApiClient;
    private readonly IMeterDataApiClient _meterDataApiClient;
    private readonly INotificationsApiClient _notificationsApiClient;
    private readonly ILogger<UserController> _logger;
    private readonly IStringLocalizer<SharedResource> _localizer;

    public UserController(
        IDashboardApiClient dashboardApiClient,
        IBillsApiClient billsApiClient,
        IMeterDataApiClient meterDataApiClient,
        INotificationsApiClient notificationsApiClient,
        ILogger<UserController> logger,
        IStringLocalizer<SharedResource> localizer)
    {
        _dashboardApiClient = dashboardApiClient;
        _billsApiClient = billsApiClient;
        _meterDataApiClient = meterDataApiClient;
        _notificationsApiClient = notificationsApiClient;
        _logger = logger;
        _localizer = localizer;
    }

    [HttpGet("dashboard")]
    public IActionResult Dashboard()
    {
        var viewModel = EndUserDashboardPageViewModel.CreateLoading("/user/dashboard/data");
        return View("~/Views/EndUser/Dashboard.cshtml", viewModel);
    }

    [HttpGet("dashboard/data")]
    public async Task<IActionResult> DashboardData(
        [FromQuery] string? range = "month",
        CancellationToken cancellationToken = default)
    {
        if (!TryNormalizeRange(range, out var selectedRange))
        {
            return BadRequest(new { message = "Range must be day, week, month, or year." });
        }

        if (!TryGetUserId(out var userId))
        {
            return StatusCode(503, new
            {
                message = "Your authenticated account could not be identified. Please sign in again."
            });
        }

        var result = await _dashboardApiClient.GetEndUserDashboardAsync(
            userId,
            selectedRange,
            cancellationToken);

        if (!result.Success || result.Value is null)
        {
            return CreateApiError(result, "The end-user dashboard could not be loaded.");
        }

        return Json(EndUserDashboardDataViewModel.FromApi(result.Value, selectedRange, _localizer));
    }

    [HttpGet("bills")]
    public async Task<IActionResult> Bills(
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
        status = NormalizeBillStatus(status);
        if (status is null && !string.IsNullOrWhiteSpace(Request.Query["filters[status]"]))
        {
            return BadRequest("Bill status filter must be Pending, Unpaid, Paid, or Overdue.");
        }

        if (!TryGetUserId(out var userId))
        {
            return View("~/Views/EndUser/Bills.cshtml", new BillsPageViewModel(
                Error: CreatePageError("Your authenticated account could not be identified. Please sign in again.")));
        }

        var sortBy = NormalizeBillSort(sort);
        var sortDirection = string.Equals(direction, "asc", StringComparison.OrdinalIgnoreCase) ? "asc" : "desc";
        var result = await _billsApiClient.GetBillsAsync(
            userId,
            page,
            pageSize,
            status,
            search,
            sortBy,
            sortDirection,
            cancellationToken);

        if (!result.Success || result.Value is null)
        {
            return View("~/Views/EndUser/Bills.cshtml", new BillsPageViewModel(
                Error: CreatePageError(result.Message ?? "Bills could not be loaded.")));
        }

        var bills = result.Value;
        var rows = bills.Items.Select(bill =>
        {
            var actions = new List<DataTableActionViewModel>
            {
                new("View", $"/user/bills/{bill.Id:D}", "btn btn-sm btn-outline-primary")
            };
            if (!string.Equals(bill.Status, "Paid", StringComparison.OrdinalIgnoreCase))
            {
                actions.Add(new DataTableActionViewModel(
                    "Pay now",
                    $"/user/bills/{bill.Id:D}/pay",
                    "btn btn-sm btn-primary"));
            }

            return new DataTableRowViewModel(
                bill.Id.ToString("D"),
                new Dictionary<string, string>
                {
                    ["meterNumber"] = bill.MeterNumber,
                    ["billingMonth"] = bill.BillingMonth,
                    ["units"] = $"{bill.Units:N2} kWh",
                    ["amount"] = bill.Amount.ToString("C", CultureInfo.GetCultureInfo("en-IN")),
                    ["dueDate"] = bill.DueDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    ["status"] = bill.Status
                },
                actions,
                new Dictionary<string, StatusBadgeViewModel>
                {
                    ["status"] = new(GetBillStatusKind(bill.Status), bill.Status)
                });
        }).ToArray();

        var table = new DataTableViewModel(
            "/user/bills",
            [
                new("meterNumber", "Meter", Sortable: false),
                new("billingMonth", "Month"),
                new("units", "Consumption"),
                new("amount", "Amount"),
                new("dueDate", "Due date"),
                new("status", "Status", Sortable: false)
            ],
            rows,
            new PaginationViewModel(
                "/user/bills",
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

        return View("~/Views/EndUser/Bills.cshtml", new BillsPageViewModel(Table: table));
    }

    [HttpGet("bills/{billId:guid}")]
    public async Task<IActionResult> BillDetails(Guid billId, CancellationToken cancellationToken = default)
    {
        var result = await _billsApiClient.GetBillAsync(billId, cancellationToken);
        if (result.NotFound)
        {
            return NotFound();
        }

        if (!result.Success || result.Value is null)
        {
            return View("~/Views/EndUser/BillDetails.cshtml", new BillDetailsPageViewModel(
                Error: CreatePageError(result.Message ?? "Bill details could not be loaded.")));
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
            "/user/bills/" + billId.ToString("D"),
            [
                new("date", "Date", Sortable: false),
                new("reading", "Reading", Sortable: false),
                new("consumption", "Consumption (kWh)", Sortable: false),
                new("cost", "Cost", Sortable: false)
            ],
            dailyRows,
            new PaginationViewModel(
                "/user/bills/" + billId.ToString("D"),
                1,
                Math.Max(1, dailyRows.Length),
                dailyRows.Length),
            EmptyMessage: "No daily breakdown is available for this bill.",
            EnableSearch: false);

        var paymentsResult = await _billsApiClient.GetBillPaymentsAsync(billId, cancellationToken);
        var payments = paymentsResult.Success && paymentsResult.Value is not null
            ? paymentsResult.Value
            : [];
        var paymentError = paymentsResult.Success
            ? null
            : paymentsResult.Message ?? "Payment history could not be loaded.";

        return View("~/Views/EndUser/BillDetails.cshtml", new BillDetailsPageViewModel(
            bill,
            dailyTable,
            Payments: payments,
            PaymentMessage: TempData["PaymentMessage"] as string,
            PaymentError: TempData["PaymentError"] as string ?? paymentError,
            LateFeeIfPaidToday: BillPaymentPageViewModel.CalculateLateFee(
                bill, DateOnly.FromDateTime(DateTime.UtcNow))));
    }

    [HttpPost("bills/{billId:guid}/razorpay/order")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateRazorpayOrder(
        Guid billId,
        [FromForm] Guid idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        if (billId == Guid.Empty || idempotencyKey == Guid.Empty)
            return BadRequest(new { message = "A valid bill and payment request key are required." });

        var result = await _billsApiClient.CreateRazorpayOrderAsync(
            billId,
            new CreateRazorpayOrderApiRequest(idempotencyKey),
            cancellationToken);
        if (!result.Success || result.Value is null)
            return StatusCode(result.Problem?.Status ?? StatusCodes.Status502BadGateway,
                new { message = result.Message ?? "Razorpay could not create the checkout order." });
        return Json(result.Value);
    }

    [HttpPost("bills/{billId:guid}/razorpay/verify")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> VerifyRazorpayPayment(
        Guid billId,
        [FromForm] string razorpay_order_id,
        [FromForm] string razorpay_payment_id,
        [FromForm] string razorpay_signature,
        CancellationToken cancellationToken = default)
    {
        if (billId == Guid.Empty) return BadRequest(new { message = "A valid bill is required." });
        var result = await _billsApiClient.VerifyRazorpayPaymentAsync(
            new VerifyRazorpayPaymentApiRequest(razorpay_order_id, razorpay_payment_id, razorpay_signature),
            cancellationToken);
        if (!result.Success || result.Value is null)
            return StatusCode(result.Problem?.Status ?? StatusCodes.Status502BadGateway,
                new { message = result.Message ?? "Razorpay could not verify the payment." });

        return Json(new
        {
            redirectUrl = Url.Action(nameof(PaymentResult), new
            {
                billId,
                transactionId = result.Value.Transaction.Id
            })
        });
    }

    [HttpPost("bills/{billId:guid}/razorpay/failure")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RecordRazorpayFailure(
        Guid billId,
        [FromForm] string orderId,
        [FromForm] string paymentId,
        [FromForm] string? failureReason,
        CancellationToken cancellationToken = default)
    {
        if (billId == Guid.Empty) return BadRequest(new { message = "A valid bill is required." });
        var result = await _billsApiClient.RecordRazorpayFailureAsync(
            new RecordRazorpayFailureApiRequest(orderId, paymentId, failureReason),
            cancellationToken);
        if (!result.Success || result.Value is null)
            return StatusCode(result.Problem?.Status ?? StatusCodes.Status502BadGateway,
                new { message = result.Message ?? "Razorpay could not confirm the failed payment." });

        return Json(new
        {
            redirectUrl = Url.Action(nameof(PaymentResult), new
            {
                billId,
                transactionId = result.Value.Transaction.Id
            })
        });
    }

    [HttpGet("bills/{billId:guid}/payments/{transactionId:guid}")]
    public async Task<IActionResult> PaymentResult(
        Guid billId,
        Guid transactionId,
        CancellationToken cancellationToken = default)
    {
        if (billId == Guid.Empty || transactionId == Guid.Empty) return BadRequest();

        var result = await _billsApiClient.GetBillPaymentsAsync(billId, cancellationToken);
        if (result.NotFound) return NotFound();
        if (result.Problem?.Status == StatusCodes.Status401Unauthorized) return Challenge();
        if (result.Problem?.Status == StatusCodes.Status403Forbidden) return Forbid();
        if (!result.Success || result.Value is null)
        {
            TempData["PaymentError"] = result.Message ?? "The payment result could not be loaded.";
            return RedirectToAction(nameof(BillDetails), new { billId });
        }

        var payment = result.Value.FirstOrDefault(item => item.Id == transactionId);
        if (payment is null) return NotFound();

        return View("~/Views/EndUser/PaymentResult.cshtml", new PaymentResultPageViewModel(payment));
    }

    [HttpGet("bills/{billId:guid}/pay")]
    public async Task<IActionResult> PayBillPage(Guid billId, CancellationToken cancellationToken = default)
    {
        if (billId == Guid.Empty) return BadRequest();

        var result = await _billsApiClient.GetBillAsync(billId, cancellationToken);
        if (result.NotFound) return NotFound();
        if (result.Problem?.Status == StatusCodes.Status401Unauthorized) return Challenge();
        if (result.Problem?.Status == StatusCodes.Status403Forbidden) return Forbid();
        if (!result.Success || result.Value is null)
        {
            TempData["PaymentError"] = result.Message ?? "The bill could not be loaded for payment.";
            return RedirectToAction(nameof(BillDetails), new { billId });
        }

        if (string.Equals(result.Value.Status, "Paid", StringComparison.OrdinalIgnoreCase))
        {
            TempData["PaymentError"] = "This bill has already been paid.";
            return RedirectToAction(nameof(BillDetails), new { billId });
        }

        return View("~/Views/EndUser/PayBill.cshtml", new BillPaymentPageViewModel(
            result.Value,
            Guid.NewGuid(),
            BillPaymentPageViewModel.CalculateLateFee(result.Value, DateOnly.FromDateTime(DateTime.UtcNow)),
            Error: TempData["PaymentError"] as string));
    }

    [HttpGet("payments/{transactionId:guid}/receipt")]
    public async Task<IActionResult> DownloadPaymentReceipt(
        Guid transactionId,
        CancellationToken cancellationToken = default)
    {
        if (transactionId == Guid.Empty) return BadRequest();

        var result = await _billsApiClient.DownloadPaymentReceiptAsync(transactionId, cancellationToken);
        if (result.NotFound) return NotFound();
        if (result.Problem?.Status == StatusCodes.Status401Unauthorized) return Challenge();
        if (result.Problem?.Status == StatusCodes.Status403Forbidden) return Forbid();
        if (result.Value is not { } download)
        {
            TempData["PaymentError"] = result.Message ?? "The payment receipt could not be downloaded.";
            return RedirectToAction(nameof(Bills));
        }

        Response.RegisterForDispose(download);
        return File(download.Content, download.ContentType, download.FileName);
    }

    [HttpGet("bills/{billId:guid}/pdf")]
    public async Task<IActionResult> DownloadBillPdf(Guid billId, CancellationToken cancellationToken = default)
    {
        if (billId == Guid.Empty)
        {
            TempData["BillDownloadError"] = _localizer["Choose a valid bill to download."].Value;
            return RedirectToAction(nameof(BillDetails), new { billId });
        }

        var result = await _billsApiClient.DownloadBillPdfAsync(billId, cancellationToken);
        if (result.NotFound) return NotFound();
        if (result.Problem?.Status == StatusCodes.Status401Unauthorized) return Challenge();
        if (result.Problem?.Status == StatusCodes.Status403Forbidden) return Forbid();
        if (result.Value is not { } download)
        {
            TempData["BillDownloadError"] = result.Message ?? _localizer["The bill PDF could not be downloaded."].Value;
            return RedirectToAction(nameof(BillDetails), new { billId });
        }

        Response.RegisterForDispose(download);
        return File(download.Content, download.ContentType, download.FileName);
    }

    [HttpGet("meter-data")]
    public async Task<IActionResult> MeterData(
        [FromQuery] string? start = null,
        [FromQuery] string? end = null,
        [FromQuery] string? range = "week",
        [FromQuery] Guid? meterId = null,
        [FromQuery] string? readingAt = null,
        CancellationToken cancellationToken = default)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var startDate = ParseDate(start, today.AddDays(-6));
        var endDate = ParseDate(end, today);
        var selectedRange = NormalizeMeterRange(range);
        var emptyMeters = Array.Empty<MeterOptionViewModel>();
        DateTimeOffset? readingAtUtc = null;

        if (!string.IsNullOrWhiteSpace(readingAt))
        {
            if (!DateTimeOffset.TryParse(readingAt, CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var parsedReadingAt))
            {
                return View("~/Views/EndUser/MeterData.cshtml", new MeterDataPageViewModel(
                    start ?? string.Empty, end ?? string.Empty, selectedRange, meterId, emptyMeters,
                    ValidationMessage: "Reading date and time is invalid."));
            }

            readingAtUtc = parsedReadingAt;
        }

        if (!DateOnly.TryParseExact(start, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _) &&
            !string.IsNullOrWhiteSpace(start))
        {
            return View("~/Views/EndUser/MeterData.cshtml", new MeterDataPageViewModel(
                start ?? string.Empty, end ?? string.Empty, selectedRange, meterId, emptyMeters,
                ValidationMessage: "Start date must use YYYY-MM-DD."));
        }

        if (!DateOnly.TryParseExact(end, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _) &&
            !string.IsNullOrWhiteSpace(end))
        {
            return View("~/Views/EndUser/MeterData.cshtml", new MeterDataPageViewModel(
                start ?? string.Empty, end ?? string.Empty, selectedRange, meterId, emptyMeters,
                ValidationMessage: "End date must use YYYY-MM-DD."));
        }

        if (startDate > endDate)
        {
            return View("~/Views/EndUser/MeterData.cshtml", new MeterDataPageViewModel(
                startDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                endDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                selectedRange,
                meterId,
                emptyMeters,
                ValidationMessage: "Start date must be on or before end date."));
        }

        if (!TryGetUserId(out var userId))
        {
            return View("~/Views/EndUser/MeterData.cshtml", CreateMeterError(startDate, endDate, selectedRange, meterId, emptyMeters,
                "Your authenticated account could not be identified. Please sign in again."));
        }

        var metersResult = await _meterDataApiClient.GetCustomerMetersAsync(
            userId,
            1,
            100,
            cancellationToken);
        if (!metersResult.Success || metersResult.Value is null)
        {
            return View("~/Views/EndUser/MeterData.cshtml", CreateMeterError(
                startDate, endDate, selectedRange, meterId, emptyMeters,
                metersResult.Message ?? "Customer meters could not be loaded."));
        }

        var meters = metersResult.Value.Items
            .Select(meter => new MeterOptionViewModel(meter.Id, meter.MeterNumber))
            .ToArray();
        if (meters.Length == 0)
        {
            return View("~/Views/EndUser/MeterData.cshtml", new MeterDataPageViewModel(
                startDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                endDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                selectedRange,
                null,
                meters,
                EmptyMessage: "No meters are assigned to this customer."));
        }

        var selectedMeterId = meterId ?? meters[0].Id;
        if (meters.All(meter => meter.Id != selectedMeterId))
        {
            return View("~/Views/EndUser/MeterData.cshtml", CreateMeterError(
                startDate, endDate, selectedRange, selectedMeterId, meters,
                "The selected meter is not assigned to this customer."));
        }

        var currentStart = AtUtcStartOfDay(startDate);
        var currentEndExclusive = AtUtcStartOfDay(endDate.AddDays(1));
        var duration = currentEndExclusive - currentStart;
        var previousStart = currentStart - duration;
        var previousEnd = currentStart.AddTicks(-1);
        var currentEnd = currentEndExclusive.AddTicks(-1);

        var currentReadingsResult = await GetAllReadingsAsync(
            selectedMeterId, currentStart, currentEnd, cancellationToken);
        if (!currentReadingsResult.Success || currentReadingsResult.Value is null)
        {
            return View("~/Views/EndUser/MeterData.cshtml", CreateMeterError(
                startDate, endDate, selectedRange, selectedMeterId, meters,
                currentReadingsResult.Message ?? "Meter readings could not be loaded."));
        }

        var previousReadingsResult = await GetAllReadingsAsync(
            selectedMeterId, previousStart, previousEnd, cancellationToken);
        if (!previousReadingsResult.Success || previousReadingsResult.Value is null)
        {
            return View("~/Views/EndUser/MeterData.cshtml", CreateMeterError(
                startDate, endDate, selectedRange, selectedMeterId, meters,
                previousReadingsResult.Message ?? "Previous-period meter readings could not be loaded."));
        }

        var currentReadings = currentReadingsResult.Value
            .OrderBy(reading => reading.ReadingTimestampUtc)
            .ToArray();
        var previousReadings = previousReadingsResult.Value
            .OrderBy(reading => reading.ReadingTimestampUtc)
            .ToArray();

        var tableReadings = currentReadings;
        if (readingAtUtc is { } selectedReadingAt)
        {
            var selectedMinuteEnd = selectedReadingAt.AddMinutes(1).AddTicks(-1);
            var selectedReadingsResult = await GetAllReadingsAsync(
                selectedMeterId, selectedReadingAt, selectedMinuteEnd, cancellationToken);
            if (!selectedReadingsResult.Success || selectedReadingsResult.Value is null)
            {
                return View("~/Views/EndUser/MeterData.cshtml", CreateMeterError(
                    startDate, endDate, selectedRange, selectedMeterId, meters,
                    selectedReadingsResult.Message ?? "Meter readings could not be loaded."));
            }

            tableReadings = selectedReadingsResult.Value
                .OrderByDescending(reading => reading.ReadingTimestampUtc)
                .ToArray();
        }

        var tableRows = tableReadings
            .OrderByDescending(reading => reading.ReadingTimestampUtc)
            .Select(reading => new DataTableRowViewModel(
                reading.Id.ToString("D"),
                new Dictionary<string, string>
                {
                    ["date"] = reading.ReadingTimestampUtc.ToUniversalTime().ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture),
                    ["reading"] = reading.ReadingValue.ToString("N2", CultureInfo.CurrentCulture),
                    ["difference"] = reading.Consumption.ToString("N2", CultureInfo.CurrentCulture),
                    ["notes"] = reading.Notes ?? string.Empty
                })).ToArray();

        var table = new DataTableViewModel(
            "/user/meter-data",
            [
                new("date", "Date", Sortable: false),
                new("reading", "Reading", Sortable: false),
                new("difference", "Difference (kWh)", Sortable: false),
                new("notes", "Notes", Sortable: false)
            ],
            tableRows,
            new PaginationViewModel("/user/meter-data", 1, Math.Max(1, tableRows.Length), tableRows.Length),
            EmptyMessage: readingAtUtc is null
                ? "No readings were found in the selected current period."
                : "No readings were found during the selected minute.",
            EnableSearch: false);

        var pageViewModel = new MeterDataPageViewModel(
            startDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            endDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            selectedRange,
            selectedMeterId,
            meters,
            BuildMeterChart(currentReadings, previousReadings, startDate, duration, selectedRange),
            table,
            currentReadings.Length == 0
                ? "No readings were found in the selected current period."
                : null,
            ReadingAtUtc: readingAtUtc?.ToString("O", CultureInfo.InvariantCulture));

        return View("~/Views/EndUser/MeterData.cshtml", pageViewModel);
    }

    [HttpGet("alerts")]
    public async Task<IActionResult> Alerts(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = DefaultPageSize,
        [FromQuery(Name = "filters[unread]")] string? unreadFilter = null,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        unreadFilter = string.IsNullOrWhiteSpace(unreadFilter) ? null : unreadFilter.Trim().ToLowerInvariant();
        if (unreadFilter is not null && unreadFilter is not ("all" or "unread"))
        {
            return BadRequest("Notification filter must be All or Unread.");
        }

        if (!TryGetUserId(out var userId))
        {
            return View("~/Views/EndUser/Alerts.cshtml", new AlertsPageViewModel(
                Error: CreatePageError("Your authenticated account could not be identified. Please sign in again.")));
        }

        var unreadOnly = unreadFilter == "unread";
        var result = await _notificationsApiClient.GetNotificationsAsync(
            userId,
            unreadOnly,
            page,
            pageSize,
            cancellationToken);
        if (!result.Success || result.Value is null)
        {
            return View("~/Views/EndUser/Alerts.cshtml", new AlertsPageViewModel(
                Error: CreatePageError(result.Message ?? "Notifications could not be loaded.")));
        }

        var notifications = result.Value;
        var rows = notifications.Items.Select(notification =>
        {
            var status = notification.IsRead ? "Read" : "Unread";
            return new DataTableRowViewModel(
                notification.Id.ToString("D"),
                new Dictionary<string, string>
                {
                    ["type"] = notification.Type,
                    ["title"] = notification.Title,
                    ["message"] = notification.Message,
                    ["createdAt"] = notification.CreatedAtUtc.ToLocalTime().ToString("g", CultureInfo.CurrentCulture),
                    ["readStatus"] = status
                },
                Badges: new Dictionary<string, StatusBadgeViewModel>
                {
                    ["readStatus"] = new(
                        notification.IsRead ? StatusBadgeKind.Deactivated : StatusBadgeKind.Warning,
                        status)
                },
                CssClass: notification.IsRead ? null : "table-row-unread");
        }).ToArray();

        var table = new DataTableViewModel(
            "/user/alerts",
            [
                new("type", "Type", Sortable: false),
                new("title", "Title", Sortable: false),
                new("message", "Message", Sortable: false),
                new("createdAt", "Received", Sortable: false),
                new("readStatus", "Status", Sortable: false)
            ],
            rows,
            new PaginationViewModel(
                "/user/alerts",
                notifications.Page,
                notifications.PageSize,
                notifications.TotalCount,
                Filters: new Dictionary<string, string> { ["unread"] = unreadFilter ?? "all" }),
            [
                new DataTableFilterViewModel("unread", "Notifications", unreadFilter, [
                    new("all", "All"),
                    new("unread", "Unread")
                ])
            ],
            EmptyMessage: unreadOnly
                ? "There are no unread notifications."
                : "No notifications are available.",
            EnableSearch: false);

        return View("~/Views/EndUser/Alerts.cshtml", new AlertsPageViewModel(Table: table));
    }

    private bool TryGetUserId(out Guid userId)
    {
        if (Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId) && userId != Guid.Empty)
        {
            return true;
        }

        _logger.LogError("End-user page cannot load because the authenticated user ID claim is missing or invalid.");
        userId = Guid.Empty;
        return false;
    }

    private IActionResult CreateApiError<T>(ApiResult<T> result, string fallback)
        where T : class
    {
        var statusCode = result.NotFound ? StatusCodes.Status404NotFound : StatusCodes.Status502BadGateway;
        if (result.Problem?.Status is int problemStatus &&
            problemStatus >= StatusCodes.Status400BadRequest &&
            problemStatus <= 599)
        {
            statusCode = problemStatus;
        }

        return StatusCode(statusCode, new { message = result.Message ?? fallback });
    }

    private ErrorStateViewModel CreatePageError(string message) =>
        new(message, "Unable to load data",
            [new("Retry", $"{Request.Path}{Request.QueryString}", "btn-outline-primary")]);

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

    private static DateOnly ParseDate(string? value, DateOnly fallback) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
            ? parsed
            : fallback;

    private static string NormalizeMeterRange(string? range) =>
        range?.Trim().ToLowerInvariant() is "day" or "week" or "month"
            ? range.Trim().ToLowerInvariant()
            : "week";

    private MeterDataPageViewModel CreateMeterError(
        DateOnly start,
        DateOnly end,
        string range,
        Guid? meterId,
        IReadOnlyList<MeterOptionViewModel> meters,
        string message) =>
        new(
            start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            end.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            range,
            meterId,
            meters,
            Error: CreatePageError(message));

    private static DateTimeOffset AtUtcStartOfDay(DateOnly date) =>
        new(date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));

    private async Task<ApiResult<IReadOnlyList<MeterReadingApiDto>>> GetAllReadingsAsync(
        Guid meterId,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken cancellationToken)
    {
        var firstPage = await _meterDataApiClient.GetReadingsAsync(
            meterId, fromUtc, toUtc, 1, MeterReadingPageSize, cancellationToken);
        if (!firstPage.Success || firstPage.Value is null)
        {
            return ApiResult<IReadOnlyList<MeterReadingApiDto>>.FromError(
                firstPage.Message ?? "Meter readings could not be loaded.", firstPage.Problem);
        }

        var readings = firstPage.Value.Items.ToList();
        var pageCount = (int)Math.Ceiling(firstPage.Value.TotalCount / (double)MeterReadingPageSize);
        for (var page = 2; page <= pageCount; page++)
        {
            var result = await _meterDataApiClient.GetReadingsAsync(
                meterId, fromUtc, toUtc, page, MeterReadingPageSize, cancellationToken);
            if (!result.Success || result.Value is null)
            {
                return ApiResult<IReadOnlyList<MeterReadingApiDto>>.FromError(
                    result.Message ?? "Meter readings could not be loaded.", result.Problem);
            }

            readings.AddRange(result.Value.Items);
        }

        return ApiResult<IReadOnlyList<MeterReadingApiDto>>.FromSuccess(readings);
    }

    private static ChartCardViewModel BuildMeterChart(
        IReadOnlyList<MeterReadingApiDto> current,
        IReadOnlyList<MeterReadingApiDto> previous,
        DateOnly startDate,
        TimeSpan duration,
        string range)
    {
        var bucketCount = range switch
        {
            "day" => 24,
            "month" => Math.Max(1, (int)Math.Ceiling(duration.TotalDays / 7d)),
            _ => Math.Max(1, (int)Math.Ceiling(duration.TotalDays))
        };

        var labels = range switch
        {
            "day" => Enumerable.Range(0, bucketCount).Select(hour => $"{hour:00}:00").ToArray(),
            "month" => Enumerable.Range(0, bucketCount).Select(index => $"Week {index + 1}").ToArray(),
            _ => Enumerable.Range(0, bucketCount)
                .Select(index => startDate.AddDays(index).ToString("MMM d", CultureInfo.CurrentCulture))
                .ToArray()
        };

        double[] Aggregate(IReadOnlyList<MeterReadingApiDto> readings, DateTimeOffset periodStart)
        {
            var values = new double[bucketCount];
            foreach (var reading in readings)
            {
                var timestamp = reading.ReadingTimestampUtc.ToUniversalTime();
                var index = range switch
                {
                    "day" => timestamp.Hour,
                    "month" => (int)((timestamp - periodStart).TotalDays / 7d),
                    _ => (int)(DateOnly.FromDateTime(timestamp.UtcDateTime).DayNumber -
                               DateOnly.FromDateTime(periodStart.UtcDateTime).DayNumber)
                };
                if (index >= 0 && index < values.Length)
                {
                    values[index] += (double)reading.Consumption;
                }
            }

            return values;
        }

        var previousStart = AtUtcStartOfDay(startDate) - duration;
        return new ChartCardViewModel(
            "meter-period-comparison",
            "Consumption comparison",
            ChartKind.Line,
            labels,
            [
                new("Previous period", Aggregate(previous, previousStart)),
                new("Selected period", Aggregate(current, AtUtcStartOfDay(startDate)))
            ],
            "Previous period is the same duration immediately before the selected dates.");
    }

    private static bool TryNormalizeRange(string? range, out string normalizedRange)
    {
        normalizedRange = range?.Trim().ToLowerInvariant() ?? string.Empty;
        return normalizedRange is "day" or "week" or "month" or "year";
    }
}
