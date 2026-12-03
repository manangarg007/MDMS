using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using MDMS.Application.UseCases.Customers;
using MDMS.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[Route("api/users")]
public sealed class UsersController : ApiControllerBase
{
    private readonly ICustomerReadService _service;
    private readonly IUserService _userService;

    public UsersController(ICustomerReadService service, IUserService userService)
    {
        _service = service;
        _userService = userService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<UserDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUsers(
        [FromQuery] Guid? zoneId = null,
        [FromQuery] UserRole? role = null,
        [FromQuery] UserStatus? status = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? sortBy = null,
        [FromQuery] string sortDirection = "asc",
        CancellationToken cancellationToken = default)
    {
        var scopeError = ScopeZoneAccess(zoneId, out var effectiveZoneId);
        if (scopeError is not null)
        {
            return scopeError;
        }

        var effectiveRole = IsAuthenticated && CurrentUserRole == UserRole.ZoneAdmin
            ? UserRole.EndUser
            : role;

        var error = ValidatePaginationAndSorting(page, pageSize, sortDirection, sortBy, CustomerReadService.IsAllowedSortField);
        if (error is not null) return BadRequestProblem(error);
        if (zoneId == Guid.Empty) return BadRequestProblem("Query parameter 'zoneId' cannot be an empty GUID.");
        if (role.HasValue && !Enum.IsDefined(role.Value)) return BadRequestProblem("Query parameter 'role' is invalid.");
        if (status.HasValue && !Enum.IsDefined(status.Value)) return BadRequestProblem("Query parameter 'status' is invalid.");

        return Ok(await _service.GetUsersAsync(
            new CustomerQueryParams(effectiveZoneId, page, pageSize, search, status, effectiveRole, sortBy, sortDirection),
            cancellationToken));
    }

    [Authorize(Policy = "EnterpriseOnly")]
    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(UserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateUser(
        Guid id,
        [FromBody] UpdateUserRequest request,
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
        {
            return BadRequestProblem("Route parameter 'id' must be a non-empty GUID.");
        }

        return Ok(await _userService.UpdateUserAsync(id, request, cancellationToken));
    }

    [Authorize(Policy = "EnterpriseOnly")]
    [HttpPatch("{id:guid}/status")]
    [ProducesResponseType(typeof(UserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetUserStatus(
        Guid id,
        [FromBody] SetUserStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
        {
            return BadRequestProblem("Route parameter 'id' must be a non-empty GUID.");
        }

        return Ok(await _userService.SetUserStatusAsync(id, request, cancellationToken));
    }
}
