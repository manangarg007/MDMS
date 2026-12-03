using MDMS.Web.Models.Api;
using MDMS.Web.ViewModels.Shared;

namespace MDMS.Web.ViewModels.Enterprise;

public sealed record ZoneViewModel(
    Guid Id,
    string Code,
    string Name,
    string AssignedAdmin,
    int TotalMeters,
    string Status,
    StatusBadgeViewModel? StatusBadge)
{
    public static ZoneViewModel FromDto(ZoneDto dto)
    {
        StatusBadgeViewModel? badge =
            Enum.TryParse<StatusBadgeKind>(dto.Status, ignoreCase: true, out var parsedStatus) && Enum.IsDefined(parsedStatus)
                ? new StatusBadgeViewModel(parsedStatus, dto.Status)
                : null;

        return new ZoneViewModel(
            dto.Id,
            dto.Code,
            dto.Name,
            string.IsNullOrWhiteSpace(dto.AdminName) ? "Unassigned" : dto.AdminName,
            dto.TotalMeters,
            dto.Status,
            badge);
    }

    public DataTableRowViewModel ToDataTableRow()
    {
        var isActive = string.Equals(Status, "Active", StringComparison.OrdinalIgnoreCase);
        var toggleAction = isActive ? "Deactivate" : "Activate";

        var badges = StatusBadge is null
            ? null
            : new Dictionary<string, StatusBadgeViewModel> { ["status"] = StatusBadge };

        return new DataTableRowViewModel(
            Id.ToString("D"),
            new Dictionary<string, string>
            {
                ["code"] = Code,
                ["name"] = Name,
                ["adminName"] = AssignedAdmin,
                ["totalMeters"] = TotalMeters.ToString(),
                ["status"] = Status
            },
            [
                new DataTableActionViewModel("View", $"/enterprise/zones/{Id:D}", "btn btn-sm btn-link"),
                new DataTableActionViewModel("Edit", $"/enterprise/zones/{Id:D}/edit", "btn btn-sm btn-outline-secondary"),
                new DataTableActionViewModel(toggleAction, string.Empty, "btn-sm btn-outline-secondary", ConfirmDialog: new ConfirmDialogViewModel(
                    toggleAction,
                    "btn-sm btn-outline-secondary",
                    new ModalViewModel($"zone-status-{Id:N}", $"{toggleAction} {Name}?",
                        "This is a confirmation placeholder. Zone status will not change in Phase 1.",
                        ConfirmLabel: "Understood", ConfirmEvent: "zone-status-placeholder")))
            ],
            badges);
    }
}
