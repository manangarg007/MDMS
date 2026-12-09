namespace MDMS.Web.ViewModels.Shared;

public enum StatCardTrendDirection
{
    Up,
    Down,
    Flat
}

public enum StatCardTrendTone
{
    Positive,
    Negative,
    Neutral
}

public sealed record StatCardTrendViewModel(
    string Value,
    StatCardTrendDirection Direction = StatCardTrendDirection.Flat,
    StatCardTrendTone Tone = StatCardTrendTone.Neutral,
    string? Description = null);

public sealed record StatCardViewModel(
    string Label,
    string Value,
    string? Hint = null,
    string? LinkUrl = null,
    string? LinkLabel = null,
    string? Icon = null,
    StatCardTrendViewModel? Trend = null);

public sealed record PageHeaderActionViewModel(string Label, string Url, string CssClass = "btn-primary");

public sealed record PageHeaderViewModel(string Title, string? Subtitle = null, IReadOnlyList<PageHeaderActionViewModel>? Actions = null);

public enum StatusBadgeKind
{
    Active,
    Deactivated,
    Pending,
    Paid,
    Overdue,
    Critical,
    Warning,
    Info,
    Maintenance
}

public sealed record StatusBadgeViewModel(StatusBadgeKind Status, string? Label = null);

public sealed record DataTableColumnViewModel(string Key, string Label, bool Sortable = true, string? CssClass = null);

public sealed record DataTableActionViewModel(
    string Label,
    string Url,
    string CssClass = "",
    bool IsDisabled = false,
    string? DisabledReason = null,
    ConfirmDialogViewModel? ConfirmDialog = null,
    bool IsDownload = false);

public sealed record DataTableRowViewModel(
    string Key,
    IReadOnlyDictionary<string, string> Values,
    IReadOnlyList<DataTableActionViewModel>? Actions = null,
    IReadOnlyDictionary<string, StatusBadgeViewModel>? Badges = null,
    string? CssClass = null);

public sealed record FilterOptionViewModel(string Value, string Label);

public sealed record DataTableFilterViewModel(
    string Name,
    string Label,
    string? SelectedValue,
    IReadOnlyList<FilterOptionViewModel> Options);

public sealed record PaginationViewModel(
    string BaseUrl,
    int Page,
    int PageSize,
    int TotalItems,
    string? Search = null,
    string? Sort = null,
    string? Direction = null,
    IReadOnlyDictionary<string, string>? Filters = null);

public sealed record DataTableViewModel(
    string ActionUrl,
    IReadOnlyList<DataTableColumnViewModel> Columns,
    IReadOnlyList<DataTableRowViewModel> Rows,
    PaginationViewModel Pagination,
    IReadOnlyList<DataTableFilterViewModel>? FilterFields = null,
    bool EnableSelection = false,
    bool IsLoading = false,
    string EmptyMessage = "No rows to display.",
    bool EnableSearch = true,
    bool ShowApplyButton = true,
    string? SelectionFormId = null,
    string EmptyTitle = "No results");

public sealed record TabItemViewModel(string Label, string Url, bool IsActive = false);

public sealed record TabsViewModel(IReadOnlyList<TabItemViewModel> Items, string? AriaLabel = null);

public sealed record EmptyStateViewModel(string Title, string Message, string? ActionLabel = null, string? ActionUrl = null);

public sealed record LoaderViewModel(string Label = "Loading", int SkeletonRows = 0, bool ShowSpinner = true);

public sealed record ErrorStateActionViewModel(string Label, string Url, string CssClass = "btn-outline-primary");

public sealed record ErrorStateViewModel(
    string Message,
    string? Title = "Something went wrong",
    IReadOnlyList<ErrorStateActionViewModel>? Actions = null);

public sealed record ModalViewModel(
    string Id,
    string Title,
    string Body,
    string CloseLabel = "Close",
    string? ConfirmLabel = null,
    string? ConfirmEvent = null,
    string Size = "",
    string? FormAction = null,
    string? FormFieldName = null,
    string? FormFieldValue = null,
    string ConfirmButtonCssClass = "btn-primary");

public sealed record ConfirmDialogViewModel(
    string TriggerLabel,
    string TriggerCssClass,
    ModalViewModel Dialog);

public sealed record ToastViewModel(
    string Id,
    string Title,
    string Message,
    string Tone = "primary",
    int DelayMilliseconds = 4000,
    bool Autohide = true);

public sealed record InputFieldViewModel(
    string Name,
    string Label,
    string? Value = null,
    string InputType = "text",
    string? Placeholder = null,
    string? Hint = null,
    string? ValidationMessage = null,
    bool Required = false,
    string? Id = null);

public sealed record SelectOptionViewModel(string Value, string Label);

public sealed record SelectFieldViewModel(
    string Name,
    string Label,
    IReadOnlyList<SelectOptionViewModel> Options,
    string? SelectedValue = null,
    string? Hint = null,
    string? ValidationMessage = null,
    bool Required = false,
    string? Id = null);

public sealed record ToggleFieldViewModel(
    string Name,
    string Label,
    bool IsChecked = false,
    string? Hint = null,
    string? ValidationMessage = null,
    string? Id = null);

public sealed record PasswordFieldViewModel(
    string Name,
    string Label,
    string? Hint = null,
    string? ValidationMessage = null,
    bool Required = false,
    string? Id = null);

public enum ChartKind
{
    Line,
    Bar,
    GroupedBar,
    Donut
}

public sealed record ChartDatasetViewModel(string Label, IReadOnlyList<double> Values);

public sealed record ChartCardViewModel(
    string Id,
    string Title,
    ChartKind Kind,
    IReadOnlyList<string> Labels,
    IReadOnlyList<ChartDatasetViewModel> Datasets,
    string? Subtitle = null);

public sealed record TimeRangeOptionViewModel(string Value, string Label);

public sealed record TimeRangeToggleViewModel(
    string Id,
    IReadOnlyList<TimeRangeOptionViewModel> Options,
    string SelectedRange);
