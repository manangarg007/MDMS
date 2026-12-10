namespace MDMS.Web.Configuration;

public enum AppRole
{
    EndUser,
    ZoneAdmin,
    EnterpriseAdmin
}

public sealed record RoleMenuItem(string Label, string Controller, string Action, string Path);

public static class RoleMenuConfiguration
{
    private static readonly IReadOnlyDictionary<AppRole, IReadOnlyList<RoleMenuItem>> Menus =
        new Dictionary<AppRole, IReadOnlyList<RoleMenuItem>>
        {
            [AppRole.EndUser] =
            [
                new("Dashboard", "User", "Dashboard", "/user/dashboard"),
                new("Bills & Payments", "User", "Bills", "/user/bills"),
                new("Meter Data", "User", "MeterData", "/user/meter-data"),
                new("Meter Alerts", "Alerts", "Index", "/alerts"),
                new("Notifications", "User", "Alerts", "/user/alerts")
            ],
            [AppRole.ZoneAdmin] =
            [
                new("Dashboard", "Zone", "Dashboard", "/zone/dashboard"),
                new("Meter Management", "Zone", "Meters", "/zone/meters"),
                new("Bulk Commands", "MeterCommands", "Index", "/meter-commands"),
                new("User Management", "Zone", "Users", "/zone/users"),
                new("Billing", "Billing", "Index", "/billing"),
                new("Reports & Analytics", "ZoneOperations", "Reports", "/zone/reports"),
                new("Alerts", "Alerts", "Index", "/alerts"),
                new("Settings", "ZoneOperations", "Settings", "/zone/settings")
            ],
            [AppRole.EnterpriseAdmin] =
            [
                new("Dashboard", "Enterprise", "Dashboard", "/enterprise/dashboard"),
                new("Zone Management", "Enterprise", "Zones", "/enterprise/zones"),
                new("Meter Management", "Enterprise", "MeterManagement", "/enterprise/meters"),
                new("Bulk Commands", "MeterCommands", "Index", "/meter-commands"),
                new("User & Role Management", "Enterprise", "UserRoleManagement", "/enterprise/user-role-management"),
                new("Billing", "Billing", "Index", "/billing"),
                new("Reports & Analytics", "Enterprise", "ReportsAnalytics", "/enterprise/reports"),
                new("Alerts", "Alerts", "Index", "/alerts"),
                new("Audit Logs", "Enterprise", "AuditLogs", "/enterprise/audit-logs"),
                new("Settings", "Enterprise", "Settings", "/enterprise/settings")
            ]
        };

    public static IReadOnlyList<RoleMenuItem> GetItems(AppRole role) => Menus[role];

    public static string GetRoleName(AppRole role) => role switch
    {
        AppRole.EndUser => "End-user",
        AppRole.ZoneAdmin => "Zone Admin",
        AppRole.EnterpriseAdmin => "Enterprise Admin",
        _ => "End-user"
    };

    public static string GetDashboardPath(AppRole role) => GetItems(role)[0].Path;

    public static AppRole? ParseRole(string? role) =>
        Enum.TryParse(role, ignoreCase: true, out AppRole parsed) && Enum.IsDefined(parsed)
            ? parsed
            : null;
}
