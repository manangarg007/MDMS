using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;

namespace MDMS.Application.UseCases.Notifications;

public sealed class NotificationReadService : INotificationReadService
{
    private readonly IApplicationDbContext _db;
    private readonly IAsyncQueryableExecutor _executor;

    public NotificationReadService(IApplicationDbContext db, IAsyncQueryableExecutor executor)
    {
        _db = db;
        _executor = executor;
    }

    public async Task<PagedResult<NotificationDto>> GetNotificationsAsync(
        NotificationQueryParams query, CancellationToken cancellationToken = default)
    {
        var (page, pageSize) = PaginationBounds.Clamp(query.Page, query.PageSize);
        var notifications = _db.Notifications;
        if (query.UserId.HasValue) notifications = notifications.Where(n => n.UserId == query.UserId.Value);
        if (query.UnreadOnly == true) notifications = notifications.Where(n => !n.IsRead);

        var sorted = notifications.OrderByDescending(n => n.CreatedAtUtc);
        var total = await _executor.CountAsync(sorted, cancellationToken);
        var items = await _executor.ToListAsync(sorted.Skip((page - 1) * pageSize).Take(pageSize)
            .Select(n => new NotificationDto(n.Id, n.Code, n.UserId, n.Type, n.Title, n.Message,
                n.IsRead, n.CreatedAtUtc, n.ReadAtUtc)), cancellationToken);
        return new PagedResult<NotificationDto>(items, total, page, pageSize);
    }
}
