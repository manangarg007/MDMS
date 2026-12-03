using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using MDMS.Application.UseCases.Customers;
using MDMS.Domain.Enums;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[Route("api/users")]
public sealed class UsersController : ApiControllerBase
{
    private readonly ICustomerReadService _service;

    public UsersController(ICustomerReadService service) => _service = service;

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
}
