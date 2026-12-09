using MDMS.Application.DTOs;

namespace MDMS.Application.Common.Interfaces;

public interface INotificationInboxService
{
    Task<UnreadNotificationCountDto> GetUnreadCountAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<NotificationDto> MarkAsReadAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<MarkAllNotificationsReadResultDto> MarkAllAsReadAsync(
        CancellationToken cancellationToken = default);
}
