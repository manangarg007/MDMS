using MDMS.Web.Configuration;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.Web.Controllers;

public sealed class DevelopmentRoleController(IWebHostEnvironment environment) : Controller
{
    [HttpPost("/dev/role")]
    [ValidateAntiForgeryToken]
    public IActionResult Switch(string role)
    {
        if (!environment.IsDevelopment())
        {
            return NotFound();
        }

        return SetRole(role);
    }

    [HttpGet("/dev/login-role/{role}")]
    public IActionResult SelectFromLogin(string role)
    {
        if (!environment.IsDevelopment())
        {
            return NotFound();
        }

        return SetRole(role);
    }

    private IActionResult SetRole(string role)
    {
        if (!Enum.TryParse(role, ignoreCase: true, out DevelopmentRole selectedRole) ||
            !Enum.IsDefined(selectedRole))
        {
            return BadRequest("Select a valid development role.");
        }

        Response.Cookies.Append(
            Services.DevContext.DevContext.CookieName,
            selectedRole.ToString(),
            new CookieOptions
            {
                HttpOnly = true,
                IsEssential = true,
                SameSite = SameSiteMode.Lax,
                Secure = Request.IsHttps,
                Expires = DateTimeOffset.UtcNow.AddDays(30)
            });

        return Redirect(RoleMenuConfiguration.GetDashboardPath(selectedRole));
    }
}
