using Microsoft.AspNetCore.Mvc;

namespace MDMS.Web.Controllers;

[Route("zone")]
public sealed class ZoneController : Controller
{
    [HttpGet("dashboard")]
    public IActionResult Dashboard() => View("~/Views/Zone/Dashboard.cshtml");

    [HttpGet("meter-management")]
    public IActionResult MeterManagement() => View("~/Views/Zone/MeterManagement.cshtml");

    [HttpGet("user-management")]
    public IActionResult UserManagement() => View("~/Views/Zone/UserManagement.cshtml");

    [HttpGet("reports-analytics")]
    public IActionResult ReportsAnalytics() => View("~/Views/Zone/ReportsAnalytics.cshtml");

    [HttpGet("alerts")]
    public IActionResult Alerts() => View("~/Views/Zone/Alerts.cshtml");

    [HttpGet("settings")]
    public IActionResult Settings() => View("~/Views/Zone/Settings.cshtml");
}
