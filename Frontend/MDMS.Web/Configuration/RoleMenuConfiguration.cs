namespace MDMS.Web.Configuration;

public enum DevelopmentRole
{
    EndUser,
    ZoneAdmin,
    EnterpriseAdmin
}

public sealed record RoleMenuItem(string Label, string Controller, string Action, string Path);

public static class RoleMenuConfiguration
{
    private static readonly IReadOnlyDictionary<DevelopmentRole, IReadOnlyList<RoleMenuItem>> Menus =
        new Dictionary<DevelopmentRole, IReadOnlyList<RoleMenuItem>>
        {
            [DevelopmentRole.EndUser] =
            [
                new("Dashboard", "User", "Dashboard", "/user/dashboard"),
                new("Bills & Payments", "User", "Bills", "/user/bills"),
                new("Meter Data", "User", "MeterData", "/user/meter-data"),
                new("Alerts", "User", "Alerts", "/user/alerts")
            ],
            [DevelopmentRole.ZoneAdmin] =
            [
                new("Dashboard", "Zone", "Dashboard", "/zone/dashboard"),
                new("Meter Management", "Zone", "Meters", "/zone/meters"),
                new("User Management", "Zone", "Users", "/zone/users"),
                new("Reports & Analytics", "ZoneOperations", "Reports", "/zone/reports"),
                new("Alerts", "ZoneOperations", "Alerts", "/zone/alerts"),
                new("Settings", "ZoneOperations", "Settings", "/zone/settings")
            ],
            [DevelopmentRole.EnterpriseAdmin] =
            [
                new("Dashboard", "Enterprise", "Dashboard", "/enterprise/dashboard"),
                new("Zone Management", "Enterprise", "Zones", "/enterprise/zones"),
                new("Meter Management", "Enterprise", "MeterManagement", "/enterprise/meter-management"),
                new("User & Role Management", "Enterprise", "UserRoleManagement", "/enterprise/user-role-management"),
                new("Reports & Analytics", "Enterprise", "ReportsAnalytics", "/enterprise/reports-analytics"),
                new("Alerts", "Enterprise", "Alerts", "/enterprise/alerts"),
                new("Audit Logs", "Enterprise", "AuditLogs", "/enterprise/audit-logs"),
                new("Settings", "Enterprise", "Settings", "/enterprise/settings")
            ]
        };

    public static IReadOnlyList<RoleMenuItem> GetItems(DevelopmentRole role) => Menus[role];

    public static string GetRoleName(DevelopmentRole role) => role switch
    {
        DevelopmentRole.EndUser => "End-user",
        DevelopmentRole.ZoneAdmin => "Zone Admin",
        DevelopmentRole.EnterpriseAdmin => "Enterprise Admin",
        _ => "End-user"
    };

    public static string GetDashboardPath(DevelopmentRole role) => GetItems(role)[0].Path;
}
