using Microsoft.AspNetCore.Mvc;

namespace MDMS.Web.Controllers;

[Route("user")]
public sealed class UserController : Controller
{
    [HttpGet("dashboard")]
    public IActionResult Dashboard() => View("~/Views/EndUser/Dashboard.cshtml");

    [HttpGet("bills")]
    public IActionResult Bills() => View("~/Views/EndUser/Bills.cshtml");

    [HttpGet("meter-data")]
    public IActionResult MeterData() => View("~/Views/EndUser/MeterData.cshtml");

    [HttpGet("alerts")]
    public IActionResult Alerts() => View("~/Views/EndUser/Alerts.cshtml");
}
