using MDMS.Application.Common.Exceptions;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.DTOs;

namespace MDMS.Application.UseCases.Notifications;

public sealed class NotificationService : INotificationInboxService
{
    private readonly IApplicationDbContext _db;
    private readonly IAsyncQueryableExecutor _executor;
    private readonly ICurrentUser _currentUser;

    public NotificationService(
        IApplicationDbContext db,
        IAsyncQueryableExecutor executor,
        ICurrentUser currentUser)
    {
        _db = db;
        _executor = executor;
        _currentUser = currentUser;
    }

    public async Task<UnreadNotificationCountDto> GetUnreadCountAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var count = await _executor.CountAsync(
            _db.Notifications.Where(n => n.UserId == userId && !n.IsRead),
            cancellationToken);

        return new UnreadNotificationCountDto(count);
    }

    public async Task<NotificationDto> MarkAsReadAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUser.IsAuthenticated || !_currentUser.UserId.HasValue)
        {
            throw new ForbiddenAccessException("Authentication is required.");
        }

        var notification = await _executor.FirstOrDefaultAsync(
            _db.Notifications.Where(n => n.Id == id),
            cancellationToken);

        if (notification is null)
        {
            throw new ResourceNotFoundException($"Notification '{id}' was not found.");
        }

        if (notification.UserId != _currentUser.UserId.Value)
        {
            throw new ForbiddenAccessException("You can only mark your own notifications as read.");
        }

        if (!notification.IsRead)
        {
            notification.IsRead = true;
            notification.ReadAtUtc = DateTimeOffset.UtcNow;
            _db.UpdateEntity(notification);
            await _db.SaveChangesAsync(cancellationToken);
        }

        return new NotificationDto(
            notification.Id,
            notification.Code,
            notification.UserId,
            notification.Type,
            notification.Title,
            notification.Message,
            notification.IsRead,
            notification.CreatedAtUtc,
            notification.ReadAtUtc);
    }

    public async Task<MarkAllNotificationsReadResultDto> MarkAllAsReadAsync(
        CancellationToken cancellationToken = default)
    {
        if (!_currentUser.IsAuthenticated || !_currentUser.UserId.HasValue)
        {
            throw new ForbiddenAccessException("Authentication is required.");
        }

        var userId = _currentUser.UserId.Value;
        var unread = await _executor.ToListAsync(
            _db.Notifications.Where(n => n.UserId == userId && !n.IsRead),
            cancellationToken);

        if (unread.Count == 0)
        {
            return new MarkAllNotificationsReadResultDto(0);
        }

        var now = DateTimeOffset.UtcNow;
        foreach (var notification in unread)
        {
            notification.IsRead = true;
            notification.ReadAtUtc = now;
            _db.UpdateEntity(notification);
        }

        await _db.SaveChangesAsync(cancellationToken);
        return new MarkAllNotificationsReadResultDto(unread.Count);
    }
}
