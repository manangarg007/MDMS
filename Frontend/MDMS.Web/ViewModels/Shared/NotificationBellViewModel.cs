using MDMS.Web.Models.Api;

namespace MDMS.Web.ViewModels.Shared;

public sealed record NotificationBellViewModel(
    IReadOnlyList<NotificationApiDto> Notifications,
    int UnreadCount,
    string AlertsPath,
    bool HasError);
