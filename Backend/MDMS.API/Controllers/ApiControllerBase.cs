using System.Security.Claims;
using MDMS.API.Security;
using MDMS.Application.Common.Models;
using MDMS.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace MDMS.API.Controllers;

[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    protected bool IsAuthenticated => User.Identity?.IsAuthenticated == true;

    protected Guid? CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    protected UserRole? CurrentUserRole =>
        Enum.TryParse<UserRole>(User.FindFirstValue(ClaimTypes.Role), out var role) ? role : null;

    protected Guid? CurrentUserZoneId =>
        Guid.TryParse(User.FindFirstValue("zoneId"), out var zoneId) ? zoneId : null;

    protected IActionResult BadRequestProblem(string detail) =>
        Problem(
            title: "Invalid request parameters",
            detail: detail,
            statusCode: StatusCodes.Status400BadRequest,
            instance: HttpContext.Request.Path);

    protected IActionResult NotFoundProblem(string detail) =>
        Problem(
            title: "Resource not found",
            detail: detail,
            statusCode: StatusCodes.Status404NotFound,
            instance: HttpContext.Request.Path);

    protected IActionResult UnauthorizedProblem(string detail = "Authentication is required.") =>
        Problem(
            title: "Unauthorized",
            detail: detail,
            statusCode: StatusCodes.Status401Unauthorized,
            instance: HttpContext.Request.Path);

    protected IActionResult ForbiddenProblem(string detail = "You do not have permission to access this resource.") =>
        Problem(
            title: "Access denied",
            detail: detail,
            statusCode: StatusCodes.Status403Forbidden,
            instance: HttpContext.Request.Path);

    protected IActionResult? EnsureReadAuthorized()
    {
        if (IsAuthenticated)
        {
            return null;
        }

        var security = HttpContext.RequestServices.GetService<IOptions<SecurityOptions>>()?.Value;
        return security is null || security.RequireAuthForReads
            ? UnauthorizedProblem()
            : null;
    }

    protected IActionResult? RequireRole(params UserRole[] allowedRoles)
    {
        var authError = EnsureReadAuthorized();
        if (authError is not null)
        {
            return authError;
        }

        if (!IsAuthenticated)
        {
            return null;
        }

        if (!CurrentUserRole.HasValue || !allowedRoles.Contains(CurrentUserRole.Value))
        {
            return ForbiddenProblem();
        }

        return null;
    }

    protected IActionResult? ScopeZoneAccess(Guid? requestedZoneId, out Guid? effectiveZoneId)
    {
        effectiveZoneId = requestedZoneId;

        var authError = EnsureReadAuthorized();
        if (authError is not null)
        {
            return authError;
        }

        if (!IsAuthenticated)
        {
            return null;
        }

        if (CurrentUserRole == UserRole.EnterpriseAdmin)
        {
            return null;
        }

        if (CurrentUserRole == UserRole.ZoneAdmin)
        {
            if (!CurrentUserZoneId.HasValue)
            {
                return ForbiddenProblem("Zone administrator account is not assigned to a zone.");
            }

            if (requestedZoneId.HasValue && requestedZoneId.Value != CurrentUserZoneId.Value)
            {
                return ForbiddenProblem("Zone administrators can only access data within their assigned zone.");
            }

            effectiveZoneId = CurrentUserZoneId.Value;
            return null;
        }

        return ForbiddenProblem();
    }

    protected string? ValidatePaginationAndSorting(
        int page,
        int pageSize,
        string sortDirection,
        string? sortBy,
        Func<string?, bool> isAllowedSortField)
    {
        if (page < 1)
        {
            return "Query parameter 'page' must be greater than or equal to 1.";
        }

        if (pageSize < 1 || pageSize > PaginationBounds.MaxPageSize)
        {
            return $"Query parameter 'pageSize' must be between 1 and {PaginationBounds.MaxPageSize}.";
        }

        if (!string.Equals(sortDirection, "asc", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(sortDirection, "desc", StringComparison.OrdinalIgnoreCase))
        {
            return "Query parameter 'sortDirection' must be 'asc' or 'desc'.";
        }

        if (!isAllowedSortField(sortBy))
        {
            return $"Query parameter 'sortBy' value '{sortBy}' is not supported for this resource.";
        }

        return null;
    }
}
