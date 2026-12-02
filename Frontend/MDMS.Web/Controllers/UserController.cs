using MDMS.Web.Services.ApiClient;
using MDMS.Web.Services.DevContext;
using MDMS.Web.ViewModels.EndUser;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.Web.Controllers;

[Route("user")]
public sealed class UserController : Controller
{
    private readonly IDashboardApiClient _dashboardApiClient;
    private readonly IDevContext _devContext;
    private readonly ILogger<UserController> _logger;

    public UserController(
        IDashboardApiClient dashboardApiClient,
        IDevContext devContext,
        ILogger<UserController> logger)
    {
        _dashboardApiClient = dashboardApiClient;
        _devContext = devContext;
        _logger = logger;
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

        if (!Guid.TryParse(_devContext.DevelopmentCustomerId, out var customerId) || customerId == Guid.Empty)
        {
            _logger.LogError("End-user dashboard cannot load because Development:CustomerId is missing or invalid.");
            return StatusCode(503, new
            {
                message = "The development customer ID is not configured. Set Development:CustomerId to a seeded customer's GUID."
            });
        }

        var result = await _dashboardApiClient.GetEndUserDashboardAsync(
            customerId,
            selectedRange,
            cancellationToken);

        if (!result.Success || result.Value is null)
        {
            return CreateApiError(result);
        }

        return Json(EndUserDashboardDataViewModel.FromApi(result.Value, selectedRange));
    }

    [HttpGet("bills")]
    public IActionResult Bills() => View("~/Views/EndUser/Bills.cshtml");

    [HttpGet("meter-data")]
    public IActionResult MeterData() => View("~/Views/EndUser/MeterData.cshtml");

    [HttpGet("alerts")]
    public IActionResult Alerts() => View("~/Views/EndUser/Alerts.cshtml");

    private static bool TryNormalizeRange(string? range, out string normalizedRange)
    {
        normalizedRange = range?.Trim().ToLowerInvariant() ?? string.Empty;
        return normalizedRange is "day" or "week" or "month" or "year";
    }

    private IActionResult CreateApiError<T>(ApiResult<T> result)
        where T : class
    {
        var statusCode = result.NotFound ? StatusCodes.Status404NotFound : StatusCodes.Status502BadGateway;
        if (result.Problem?.Status is int problemStatus &&
            problemStatus >= StatusCodes.Status400BadRequest &&
            problemStatus <= 599)
        {
            statusCode = problemStatus;
        }

        return StatusCode(statusCode, new
        {
            message = result.Message ?? "The end-user dashboard could not be loaded."
        });
    }
}
