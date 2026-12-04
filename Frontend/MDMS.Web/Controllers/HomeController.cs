using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using MDMS.Web.Models;
using System.Security.Claims;
using MDMS.Web.Configuration;

namespace MDMS.Web.Controllers;

public class HomeController : Controller
{
    public IActionResult Index()
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return Redirect("/login?returnUrl=%2F");
        }

        var roleValue = User.FindFirst(ClaimTypes.Role)?.Value;
        return Enum.TryParse(roleValue, ignoreCase: true, out DevelopmentRole role) && Enum.IsDefined(role)
            ? Redirect(RoleMenuConfiguration.GetDashboardPath(role))
            : Redirect("/login");
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
