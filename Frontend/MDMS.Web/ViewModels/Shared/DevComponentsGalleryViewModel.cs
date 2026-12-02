namespace MDMS.Web.ViewModels.Shared;

/// <summary>Development gallery data only. CreateSample supplies visibly illustrative values for the component showcase.</summary>
public sealed record DevComponentsGalleryViewModel(
    PageHeaderViewModel PageHeader,
    IReadOnlyList<StatCardViewModel> StatCards,
    IReadOnlyList<StatusBadgeViewModel> StatusBadges,
    DataTableViewModel DataTable,
    DataTableViewModel DataTableLoading,
    DataTableViewModel DataTableEmpty,
    PaginationViewModel Pagination,
    TabsViewModel Tabs,
    EmptyStateViewModel EmptyState,
    LoaderViewModel Loader,
    ErrorStateViewModel ErrorState,
    ModalViewModel Modal,
    ConfirmDialogViewModel ConfirmDialog,
    ToastViewModel Toast,
    InputFieldViewModel InputField,
    SelectFieldViewModel SelectField,
    ToggleFieldViewModel ToggleField,
    PasswordFieldViewModel PasswordField,
    TimeRangeToggleViewModel TimeRangeToggle,
    IReadOnlyList<ChartCardViewModel> Charts)
{
    public static DevComponentsGalleryViewModel CreateSample()
    {
        var filters = new Dictionary<string, string> { ["status"] = "Active" };
        var pagination = new PaginationViewModel(
            "/dev/components", Page: 2, PageSize: 5, TotalItems: 23,
            Search: "North", Sort: "name", Direction: "asc", Filters: filters);

        var columns = new[]
        {
            new DataTableColumnViewModel("name", "Name"),
            new DataTableColumnViewModel("meter", "Meter"),
            new DataTableColumnViewModel("status", "Status", Sortable: false),
            new DataTableColumnViewModel("lastRead", "Last read")
        };

        var rows = new[]
        {
            MakeRow("sample-101", "North sample 101", "MD-0101", "Active", "Today, 09:30"),
            MakeRow("sample-102", "North sample 102", "MD-0102", "Pending", "Today, 09:15"),
            MakeRow("sample-103", "North sample 103", "MD-0103", "Active", "Today, 08:50"),
            MakeRow("sample-104", "North sample 104", "MD-0104", "Warning", "Yesterday, 18:10"),
            MakeRow("sample-105", "North sample 105", "MD-0105", "Active", "Yesterday, 17:45")
        };

        var dataTable = new DataTableViewModel(
            "/dev/components",
            columns,
            rows,
            pagination,
            FilterFields:
            [
                new DataTableFilterViewModel("status", "Status", "Active",
                [
                    new FilterOptionViewModel("", "All statuses"),
                    new FilterOptionViewModel("Active", "Active"),
                    new FilterOptionViewModel("Pending", "Pending"),
                    new FilterOptionViewModel("Warning", "Warning")
                ])
            ],
            EnableSelection: true);

        var charts = new[]
        {
            new ChartCardViewModel("sample-line-chart", "Line chart", ChartKind.Line,
                ["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"],
                [new ChartDatasetViewModel("Sample usage", [18, 22, 19, 27, 25, 31, 28])],
                "Illustrative trend"),
            new ChartCardViewModel("sample-bar-chart", "Bar chart", ChartKind.Bar,
                ["North", "South", "East", "West"],
                [new ChartDatasetViewModel("Sample meters", [14, 21, 17, 12])]),
            new ChartCardViewModel("sample-grouped-chart", "Grouped bar chart", ChartKind.GroupedBar,
                ["Q1", "Q2", "Q3", "Q4"],
                [new ChartDatasetViewModel("Sample series A", [12, 19, 15, 22]), new ChartDatasetViewModel("Sample series B", [9, 14, 18, 20])]),
            new ChartCardViewModel("sample-donut-chart", "Donut chart", ChartKind.Donut,
                ["Active", "Pending", "Deactivated"],
                [new ChartDatasetViewModel("Sample distribution", [64, 23, 13])])
        };

        return new DevComponentsGalleryViewModel(
            new PageHeaderViewModel("Reusable components", "Development gallery with illustrative values.",
                [new PageHeaderActionViewModel("Secondary action", "#component-cards", "btn-outline-primary")]),
            [
                new StatCardViewModel("Sample meters", "1,284", "+4.2% in this sample period", "#component-charts", "View chart samples"),
                new StatCardViewModel("Sample readings", "98.6%", "Illustrative availability"),
                new StatCardViewModel("Sample alerts", "12", "3 marked critical"),
                new StatCardViewModel("Sample zones", "08", "Values shown for component preview")
            ],
            Enum.GetValues<StatusBadgeKind>().Select(status => new StatusBadgeViewModel(status)).ToArray(),
            dataTable,
            dataTable with { Rows = [], IsLoading = true },
            dataTable with { Rows = [], IsLoading = false, EmptyMessage = "No rows match the current sample filters." },
            pagination,
            new TabsViewModel(
                [new TabItemViewModel("Overview", "#tab-overview", true), new TabItemViewModel("Activity", "#tab-activity"), new TabItemViewModel("History", "#tab-history")],
                "Sample content tabs"),
            new EmptyStateViewModel("Nothing to show", "This state appears when a result set contains no items.", "Reset filters", "#component-table"),
            new LoaderViewModel("Loading sample results", SkeletonRows: 3),
            new ErrorStateViewModel("The sample request could not be completed.", "Example error state",
                [new ErrorStateActionViewModel("Retry", "/dev/components"), new ErrorStateActionViewModel("Go to dashboard", "/user/dashboard", "btn-outline-secondary")]),
            new ModalViewModel("sample-modal", "Example modal", "A reusable modal body supplied by the caller.", ConfirmLabel: "Continue", ConfirmEvent: "gallery-modal-confirmed"),
            new ConfirmDialogViewModel("Open confirm dialog", "btn-outline-danger",
                new ModalViewModel("sample-confirm-dialog", "Confirm action", "This generic dialog only raises a browser event.", ConfirmLabel: "Confirm", ConfirmEvent: "gallery-confirm-dialog-confirmed")),
            new ToastViewModel("sample-toast", "Example toast", "This is a temporary sample notification.", Tone: "success", DelayMilliseconds: 5000),
            new InputFieldViewModel("sampleEmail", "Email address", "user@example.test", InputType: "email", Hint: "Sample input field.", ValidationMessage: "Example validation message."),
            new SelectFieldViewModel("sampleRegion", "Sample region",
                [new SelectOptionViewModel("north", "North"), new SelectOptionViewModel("south", "South"), new SelectOptionViewModel("east", "East")],
                "north", Hint: "Sample select field."),
            new ToggleFieldViewModel("sampleEnabled", "Enable sample preference", IsChecked: true, Hint: "Sample toggle field."),
            new PasswordFieldViewModel("samplePassword", "Password", Hint: "Use the button to reveal or conceal the sample value."),
            new TimeRangeToggleViewModel("sample-time-range",
                [new TimeRangeOptionViewModel("day", "Day"), new TimeRangeOptionViewModel("week", "Week"), new TimeRangeOptionViewModel("month", "Month")], "week"),
            charts);
    }

    private static DataTableRowViewModel MakeRow(string key, string name, string meter, string status, string lastRead) =>
        new(key,
            new Dictionary<string, string>
            {
                ["name"] = name,
                ["meter"] = meter,
                ["status"] = status,
                ["lastRead"] = lastRead
            },
            [new DataTableActionViewModel("View", "#component-table"), new DataTableActionViewModel("Details", "#component-table", "text-secondary")]);
}
