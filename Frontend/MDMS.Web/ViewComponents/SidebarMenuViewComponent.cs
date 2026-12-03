using MDMS.Web.Configuration;
using MDMS.Web.Services.DevContext;
using MDMS.Web.ViewModels.Shared;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.Web.ViewComponents;

public sealed class SidebarMenuViewComponent : ViewComponent
{
    private readonly IDevContext _devContext;

    public SidebarMenuViewComponent(IDevContext devContext)
    {
        _devContext = devContext;
    }

    public IViewComponentResult Invoke()
    {
        var controller = Convert.ToString(ViewContext.RouteData.Values["controller"]);
        var action = NormalizeMenuAction(controller, Convert.ToString(ViewContext.RouteData.Values["action"]));
        var role = _devContext.CurrentRole;
        var items = RoleMenuConfiguration.GetItems(role)
            .Select(item => new SidebarMenuItemViewModel(
                item.Label,
                item.Path,
                string.Equals(item.Controller, controller, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(item.Action, action, StringComparison.OrdinalIgnoreCase)))
            .ToArray();

        return View(new SidebarMenuViewModel(role, RoleMenuConfiguration.GetRoleName(role), items));
    }

    private static string? NormalizeMenuAction(string? controller, string? action)
    {
        if (string.Equals(controller, "User", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(action, "BillDetails", StringComparison.OrdinalIgnoreCase))
        {
            return "Bills";
        }

        if (string.Equals(controller, "ZoneOperations", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(action, "GenerateReport", StringComparison.OrdinalIgnoreCase))
        {
            return "Reports";
        }

        if (!string.Equals(controller, "Zone", StringComparison.OrdinalIgnoreCase))
        {
            if (string.Equals(controller, "Enterprise", StringComparison.OrdinalIgnoreCase) &&
                action?.ToLowerInvariant() is "zonedetails" or "addzone" or "editzone")
            {
                return "Zones";
            }
            return action;
        }

        return action?.ToLowerInvariant() switch
        {
            "addmeter" or "meterdetails" or "metermanagement" => "Meters",
            "userdetails" or "usermanagement" => "Users",
            _ => action
        };
    }
}
