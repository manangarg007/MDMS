using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;

namespace MDMS.Application.Common.Interfaces;

public interface INotificationReadService
{
    Task<PagedResult<NotificationDto>> GetNotificationsAsync(
        NotificationQueryParams query,
        CancellationToken cancellationToken = default);
}
