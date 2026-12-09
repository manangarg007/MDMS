using MDMS.Web.Models.Api;
using MDMS.Web.Services.ApiClient;
using MDMS.Web.ViewModels.MeterCommands;
using MDMS.Web.ViewModels.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.Web.Controllers;

[Route("meter-commands")]
[Authorize(Roles = "ZoneAdmin,EnterpriseAdmin")]
public sealed class MeterCommandsController : Controller
{
    private const int DefaultCreatePageSize = 25;
    private const int DefaultDetailsPageSize = 15;
    private static readonly HashSet<string> AllowedCommandTypes = new(StringComparer.Ordinal)
    {
        "PingMeter",
        "RequestLatestReading"
    };

    private readonly IMetersApiClient _metersApiClient;
    private readonly IMeterCommandsApiClient _meterCommandsApiClient;
    private readonly ILogger<MeterCommandsController> _logger;

    public MeterCommandsController(
        IMetersApiClient metersApiClient,
        IMeterCommandsApiClient meterCommandsApiClient,
        ILogger<MeterCommandsController> logger)
    {
        _metersApiClient = metersApiClient;
        _meterCommandsApiClient = meterCommandsApiClient;
        _logger = logger;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(
        [FromQuery] string? search = null,
        [FromQuery] string? status = "Active",
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = DefaultCreatePageSize,
        CancellationToken cancellationToken = default)
    {
        var model = await BuildCreateViewModelAsync(
            commandType: "PingMeter",
            selectedMeterIds: [],
            search: search,
            statusFilter: status,
            page: page,
            pageSize: pageSize,
            errorMessage: null,
            cancellationToken: cancellationToken);

        return View("~/Views/MeterCommands/Index.cshtml", await LoadRecentCommandsAsync(model, cancellationToken));
    }

    [HttpPost("")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Submit(
        [FromForm] string? commandType,
        [FromForm] List<Guid>? meterIds,
        [FromForm] string? search,
        [FromForm] string? statusFilter,
        [FromForm] int page = 1,
        [FromForm] int pageSize = DefaultCreatePageSize,
        CancellationToken cancellationToken = default)
    {
        var selectedIds = meterIds?.Where(id => id != Guid.Empty).Distinct().ToList() ?? [];
        var normalizedCommandType = string.IsNullOrWhiteSpace(commandType) ? "PingMeter" : commandType.Trim();

        string? validationError = null;
        if (!AllowedCommandTypes.Contains(normalizedCommandType))
        {
            validationError = "Please select a valid command type.";
        }
        else if (selectedIds.Count == 0)
        {
            validationError = "Please select at least one meter to run the bulk command.";
        }

        if (validationError is null)
        {
            var apiResult = await _meterCommandsApiClient.CreateBulkCommandAsync(
                new CreateBulkCommandApiRequest(normalizedCommandType, selectedIds),
                cancellationToken);

            if (apiResult.Success && apiResult.Value is not null)
            {
                TempData["BulkCommandSuccess"] = "Bulk command request submitted.";
                return RedirectToAction(nameof(Details), new { requestId = apiResult.Value.Id });
            }

            validationError = apiResult.Message ?? "Could not submit bulk command request.";
        }

        var model = await BuildCreateViewModelAsync(
            commandType: normalizedCommandType,
            selectedMeterIds: selectedIds,
            search: search,
            statusFilter: statusFilter,
            page: page,
            pageSize: pageSize,
            errorMessage: validationError,
            cancellationToken: cancellationToken);

        return View("~/Views/MeterCommands/Index.cshtml", await LoadRecentCommandsAsync(model, cancellationToken));
    }

    [HttpGet("{requestId:guid}")]
    public async Task<IActionResult> Details(
        Guid requestId,
        [FromQuery] string? status = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = DefaultDetailsPageSize,
        CancellationToken cancellationToken = default)
    {
        var summaryResult = await _meterCommandsApiClient.GetBulkCommandRequestByIdAsync(requestId, cancellationToken);
        if (!summaryResult.Success || summaryResult.Value is null)
        {
            return View("~/Views/MeterCommands/Details.cshtml", new BulkCommandStatusPageViewModel
            {
                RequestId = requestId,
                StatusFilter = status,
                Search = search,
                Page = page,
                PageSize = pageSize,
                Error = new ErrorStateViewModel(
                    summaryResult.NotFound ? "Bulk Command Not Found" : "Unable to Load Bulk Command",
                    summaryResult.Message ?? "The requested bulk command could not be loaded.")
            });
        }

        var commandsResult = await _meterCommandsApiClient.GetMeterCommandsAsync(
            requestId,
            new MeterCommandsQueryRequest(page < 1 ? 1 : page, pageSize < 1 ? DefaultDetailsPageSize : pageSize, status, search),
            cancellationToken);

        if (!commandsResult.Success)
        {
            return View("~/Views/MeterCommands/Details.cshtml", new BulkCommandStatusPageViewModel
            {
                RequestId = requestId,
                Summary = summaryResult.Value,
                StatusFilter = status,
                Search = search,
                Page = page,
                PageSize = pageSize,
                Error = new ErrorStateViewModel(
                    "Unable to Load Meter Commands",
                    commandsResult.Message ?? "Could not load per-meter command results.")
            });
        }

        var summary = summaryResult.Value;
        var shouldAutoRefresh = summary.Status is "Pending" or "Queued" or "Processing";

        return View("~/Views/MeterCommands/Details.cshtml", new BulkCommandStatusPageViewModel
        {
            RequestId = requestId,
            Summary = summary,
            Commands = commandsResult.Value,
            StatusFilter = status,
            Search = search,
            Page = commandsResult.Value?.Page ?? page,
            PageSize = commandsResult.Value?.PageSize ?? pageSize,
            ShouldAutoRefresh = shouldAutoRefresh
        });
    }

    private async Task<BulkCommandCreatePageViewModel> LoadRecentCommandsAsync(
        BulkCommandCreatePageViewModel model,
        CancellationToken cancellationToken)
    {
        var result = await _meterCommandsApiClient.GetRecentBulkCommandsAsync(cancellationToken);
        return result.Success && result.Value is not null
            ? model with { RecentCommands = result.Value.Items }
            : model with { RecentCommandsError = result.Message ?? "Could not load recent bulk commands." };
    }

    private async Task<BulkCommandCreatePageViewModel> BuildCreateViewModelAsync(
        string commandType,
        IReadOnlyList<Guid> selectedMeterIds,
        string? search,
        string? statusFilter,
        int page,
        int pageSize,
        string? errorMessage,
        CancellationToken cancellationToken)
    {
        Guid? zoneId = null;
        if (User.IsInRole("ZoneAdmin"))
        {
            if (!Guid.TryParse(User.FindFirst("zoneId")?.Value, out var parsedZoneId) || parsedZoneId == Guid.Empty)
            {
                return new BulkCommandCreatePageViewModel
                {
                    CommandType = commandType,
                    SelectedMeterIds = selectedMeterIds.ToHashSet(),
                    Search = search,
                    StatusFilter = statusFilter,
                    Page = page,
                    PageSize = pageSize,
                    ErrorMessage = errorMessage,
                    LoadError = new ErrorStateViewModel(
                        "Zone Scope Unavailable",
                        "Your assigned zone could not be identified. Please sign in again.")
                };
            }

            zoneId = parsedZoneId;
        }

        var normalizedPage = page < 1 ? 1 : page;
        var normalizedPageSize = pageSize is < 1 or > 100 ? DefaultCreatePageSize : pageSize;

        try
        {
            var pagedMeters = await _metersApiClient.GetMetersAsync(
                new MeterQueryRequest(
                    ZoneId: zoneId,
                    Page: normalizedPage,
                    PageSize: normalizedPageSize,
                    Search: search,
                    Status: string.IsNullOrWhiteSpace(statusFilter) ? null : statusFilter),
                cancellationToken);

            return new BulkCommandCreatePageViewModel
            {
                Meters = pagedMeters.Items,
                SelectedMeterIds = selectedMeterIds.ToHashSet(),
                CommandType = commandType,
                Search = search,
                StatusFilter = statusFilter,
                Page = pagedMeters.Page,
                PageSize = pagedMeters.PageSize,
                TotalCount = pagedMeters.TotalCount,
                ErrorMessage = errorMessage
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load meters for bulk command selection.");
            return new BulkCommandCreatePageViewModel
            {
                CommandType = commandType,
                SelectedMeterIds = selectedMeterIds.ToHashSet(),
                Search = search,
                StatusFilter = statusFilter,
                Page = normalizedPage,
                PageSize = normalizedPageSize,
                ErrorMessage = errorMessage,
                LoadError = new ErrorStateViewModel(
                    "Unable to Load Meters",
                    "Could not load meters from the Backend API. Please try again.")
            };
        }
    }
}
