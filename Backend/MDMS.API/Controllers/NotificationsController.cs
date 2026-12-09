using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[Route("api/notifications")]
public sealed class NotificationsController : ApiControllerBase
{
    private readonly INotificationReadService _service;
    private readonly INotificationInboxService _notificationService;

    public NotificationsController(
        INotificationReadService service,
        INotificationInboxService notificationService)
    {
        _service = service;
        _notificationService = notificationService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<NotificationDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetNotifications(
        [FromQuery] Guid? userId = null,
        [FromQuery] bool? unreadOnly = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var authError = EnsureReadAuthorized();
        if (authError is not null) return authError;

        var effectiveUserId = userId;
        if (IsAuthenticated)
        {
            if (!CurrentUserId.HasValue) return UnauthorizedProblem();
            if (userId.HasValue && userId.Value != CurrentUserId.Value)
                return ForbiddenProblem("You can only view your own notifications.");
            effectiveUserId = CurrentUserId.Value;
        }

        if (page < 1) return BadRequestProblem("Query parameter 'page' must be greater than or equal to 1.");
        if (pageSize < 1 || pageSize > PaginationBounds.MaxPageSize)
            return BadRequestProblem($"Query parameter 'pageSize' must be between 1 and {PaginationBounds.MaxPageSize}.");
        if (userId == Guid.Empty) return BadRequestProblem("Query parameter 'userId' cannot be an empty GUID.");

        return Ok(await _service.GetNotificationsAsync(
            new NotificationQueryParams(effectiveUserId, unreadOnly, page, pageSize), cancellationToken));
    }

    [HttpGet("unread-count")]
    [ProducesResponseType(typeof(UnreadNotificationCountDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUnreadCount(
        [FromQuery] Guid? userId = null,
        CancellationToken cancellationToken = default)
    {
        var authError = EnsureReadAuthorized();
        if (authError is not null) return authError;

        var targetUserId = userId;
        if (IsAuthenticated)
        {
            if (!CurrentUserId.HasValue) return UnauthorizedProblem();
            if (userId.HasValue && userId.Value != CurrentUserId.Value)
                return ForbiddenProblem("You can only view your own unread notification count.");
            targetUserId = CurrentUserId.Value;
        }

        if (!targetUserId.HasValue || targetUserId.Value == Guid.Empty)
            return BadRequestProblem("Query parameter 'userId' must be a non-empty GUID.");

        return Ok(await _notificationService.GetUnreadCountAsync(targetUserId.Value, cancellationToken));
    }

    [Authorize]
    [HttpPatch("{id:guid}/read")]
    [ProducesResponseType(typeof(NotificationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> MarkAsRead(Guid id, CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty) return BadRequestProblem("Route parameter 'id' must be a non-empty GUID.");
        return Ok(await _notificationService.MarkAsReadAsync(id, cancellationToken));
    }

    [Authorize]
    [HttpPatch("read-all")]
    [ProducesResponseType(typeof(MarkAllNotificationsReadResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> MarkAllAsRead(CancellationToken cancellationToken = default) =>
        Ok(await _notificationService.MarkAllAsReadAsync(cancellationToken));
}
