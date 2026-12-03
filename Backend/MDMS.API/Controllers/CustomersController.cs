using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using MDMS.Application.UseCases.Customers;
using MDMS.Domain.Enums;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[Route("api/customers")]
public sealed class CustomersController : ApiControllerBase
{
    private readonly ICustomerReadService _customerReadService;
    private readonly ILogger<CustomersController> _logger;

    public CustomersController(
        ICustomerReadService customerReadService,
        ILogger<CustomersController> logger)
    {
        _customerReadService = customerReadService;
        _logger = logger;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<CustomerDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetCustomers(
        [FromQuery] Guid? zoneId = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? search = null,
        [FromQuery] UserStatus? status = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string sortDirection = "asc",
        CancellationToken cancellationToken = default)
    {
        var scopeError = ScopeZoneAccess(zoneId, out var effectiveZoneId);
        if (scopeError is not null)
        {
            return scopeError;
        }

        var validationError = ValidatePaginationAndSorting(
            page,
            pageSize,
            sortDirection,
            sortBy,
            CustomerReadService.IsAllowedSortField);

        if (validationError is not null)
        {
            return BadRequestProblem(validationError);
        }

        if (status.HasValue && !Enum.IsDefined(status.Value))
        {
            return BadRequestProblem("Query parameter 'status' is invalid.");
        }

        if (zoneId == Guid.Empty)
        {
            return BadRequestProblem("Query parameter 'zoneId' cannot be an empty GUID.");
        }

        _logger.LogDebug("Fetching customers page {Page} (size {PageSize})", page, pageSize);

        var result = await _customerReadService.GetCustomersAsync(
            new CustomerQueryParams(effectiveZoneId, page, pageSize, search, status, UserRole.EndUser, sortBy, sortDirection),
            cancellationToken);

        return Ok(result);
    }

    [HttpGet("{id}")]
    [ProducesResponseType(typeof(CustomerDetailsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCustomerById(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var authError = EnsureReadAuthorized();
        if (authError is not null)
        {
            return authError;
        }

        if (id == Guid.Empty)
        {
            return BadRequestProblem("Route parameter 'id' must be a non-empty GUID.");
        }

        if (IsAuthenticated && CurrentUserRole == UserRole.EndUser && CurrentUserId != id)
        {
            return ForbiddenProblem("You can only view your own customer profile.");
        }

        var customer = await _customerReadService.GetCustomerByIdAsync(id, cancellationToken);
        if (customer is null)
        {
            return NotFoundProblem($"Customer '{id}' was not found.");
        }

        if (IsAuthenticated && CurrentUserRole == UserRole.ZoneAdmin && customer.ZoneId != CurrentUserZoneId)
        {
            return ForbiddenProblem("Zone administrators can only view customers within their assigned zone.");
        }

        return Ok(customer);
    }
}
