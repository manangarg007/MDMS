using MDMS.Web.Configuration;

namespace MDMS.Web.ViewModels.Shared;

public sealed record SidebarMenuItemViewModel(string Label, string Path, bool IsActive);

public sealed record SidebarMenuViewModel(
    AppRole CurrentRole,
    string RoleName,
    IReadOnlyList<SidebarMenuItemViewModel> Items);
