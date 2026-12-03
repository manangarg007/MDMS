using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[Route("api/notifications")]
public sealed class NotificationsController : ApiControllerBase
{
    private readonly INotificationReadService _service;

    public NotificationsController(INotificationReadService service) => _service = service;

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
}
