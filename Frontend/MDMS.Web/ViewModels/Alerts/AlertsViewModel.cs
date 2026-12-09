using MDMS.Web.ViewModels.Shared;

namespace MDMS.Web.ViewModels.Alerts;

public sealed record AlertsViewModel(DataTableViewModel? Table = null, ErrorStateViewModel? Error = null);
