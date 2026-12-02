using MDMS.Web.ViewModels.Shared;

namespace MDMS.Web.ViewModels.Enterprise;

public enum ZonesPageState
{
    Loading,
    Empty,
    Ready,
    Error
}

public sealed record ZonesPageViewModel(
    ZonesPageState State,
    DataTableViewModel? Table = null,
    ErrorStateViewModel? Error = null);
