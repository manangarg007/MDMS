using Microsoft.AspNetCore.Mvc;

namespace MDMS.Web.Controllers;

[Route("enterprise")]
public sealed class EnterpriseController : Controller
{
    [HttpGet("dashboard")]
    public IActionResult Dashboard() => View("~/Views/Enterprise/Dashboard.cshtml");

    [HttpGet("zone-management")]
    public IActionResult ZoneManagement() => View("~/Views/Enterprise/ZoneManagement.cshtml");

    [HttpGet("meter-management")]
    public IActionResult MeterManagement() => View("~/Views/Enterprise/MeterManagement.cshtml");

    [HttpGet("user-role-management")]
    public IActionResult UserRoleManagement() => View("~/Views/Enterprise/UserRoleManagement.cshtml");

    [HttpGet("reports-analytics")]
    public IActionResult ReportsAnalytics() => View("~/Views/Enterprise/ReportsAnalytics.cshtml");

    [HttpGet("alerts")]
    public IActionResult Alerts() => View("~/Views/Enterprise/Alerts.cshtml");

    [HttpGet("audit-logs")]
    public IActionResult AuditLogs() => View("~/Views/Enterprise/AuditLogs.cshtml");

    [HttpGet("settings")]
    public IActionResult Settings() => View("~/Views/Enterprise/Settings.cshtml");
}
