using Microsoft.AspNetCore.Mvc;

namespace MDMS.Web.Controllers;

public sealed class ProfileController : Controller
{
    [HttpGet("/profile")]
    public IActionResult Index() => View("~/Views/Profile/Index.cshtml");

    [HttpGet("/settings")]
    public IActionResult Settings() => View("~/Views/Profile/Settings.cshtml");
}
