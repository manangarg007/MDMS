using MDMS.Web.Models.Api;
using MDMS.Web.ViewModels.Shared;

namespace MDMS.Web.ViewModels.MeterCommands;

public sealed record BulkCommandCreatePageViewModel
{
    public IReadOnlyList<MeterApiDto> Meters { get; init; } = [];
    public IReadOnlySet<Guid> SelectedMeterIds { get; init; } = new HashSet<Guid>();
    public string CommandType { get; init; } = "PingMeter";
    public string? Search { get; init; }
    public string? StatusFilter { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 25;
    public int TotalCount { get; init; }
    public int TotalPages => PageSize > 0 ? (int)Math.Ceiling(TotalCount / (double)PageSize) : 0;
    public string? ErrorMessage { get; init; }
    public ErrorStateViewModel? LoadError { get; init; }
    public IReadOnlyList<BulkCommandRequestSummaryApiDto> RecentCommands { get; init; } = [];
    public string? RecentCommandsError { get; init; }
}

public sealed class BulkCommandStatusPageViewModel
{
    public Guid RequestId { get; init; }
    public BulkCommandRequestSummaryApiDto? Summary { get; init; }
    public PagedResultDto<MeterCommandApiDto>? Commands { get; init; }
    public string? StatusFilter { get; init; }
    public string? Search { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 15;
    public bool ShouldAutoRefresh { get; init; }
    public ErrorStateViewModel? Error { get; init; }
}
