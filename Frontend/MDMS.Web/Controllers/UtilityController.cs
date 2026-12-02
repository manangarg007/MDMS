using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.Web.Controllers;

public sealed class UtilityController(IWebHostEnvironment environment) : Controller
{
    [HttpGet("/utility/not-found")]
    public IActionResult NotFoundPage() => View("~/Views/Utility/NotFound.cshtml");

    [HttpGet("/utility/server-error")]
    public IActionResult ServerError() => View("~/Views/Utility/ServerError.cshtml");

    [HttpGet("/maintenance")]
    public IActionResult Maintenance() => View("~/Views/Utility/Maintenance.cshtml");

    [HttpGet("/access-denied")]
    public IActionResult AccessDenied() => View("~/Views/Utility/AccessDenied.cshtml");

    [HttpGet("/dev/force-error")]
    public IActionResult ForceError()
    {
        if (!environment.IsDevelopment())
        {
            return NotFound();
        }

        throw new InvalidOperationException("Development-only forced exception for the utility error page.");
    }
}
