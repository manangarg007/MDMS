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
        var toggleAction = string.Equals(Status, "Active", StringComparison.OrdinalIgnoreCase)
            ? "Deactivate"
            : string.Equals(Status, "Deactivated", StringComparison.OrdinalIgnoreCase)
                ? "Activate"
                : "Activate/Deactivate";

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
                new DataTableActionViewModel("Edit", string.Empty, "btn-outline-secondary", IsDisabled: true, DisabledReason: "Editing is not available in this prototype."),
                new DataTableActionViewModel(toggleAction, string.Empty, "btn-outline-secondary", IsDisabled: true, DisabledReason: "Zone status changes are not available in this prototype.")
            ],
            badges);
    }
}
