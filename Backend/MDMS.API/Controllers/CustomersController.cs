using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using MDMS.Application.UseCases.Customers;
using MDMS.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[Route("api/customers")]
public sealed class CustomersController : ApiControllerBase
{
    private readonly ICustomerReadService _customerReadService;
    private readonly ICustomerService _customerService;
    private readonly ILogger<CustomersController> _logger;

    public CustomersController(
        ICustomerReadService customerReadService,
        ICustomerService customerService,
        ILogger<CustomersController> logger)
    {
        _customerReadService = customerReadService;
        _customerService = customerService;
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

    [Authorize(Roles = nameof(UserRole.ZoneAdmin))]
    [HttpPost]
    [ProducesResponseType(typeof(CustomerDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> CreateCustomer(
        [FromBody] CreateCustomerRequest request,
        CancellationToken cancellationToken = default)
    {
        var created = await _customerService.CreateCustomerAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetCustomerById), new { id = created.Id }, created);
    }

    [Authorize(Roles = nameof(UserRole.ZoneAdmin))]
    [HttpPost("import/validate")]
    [ProducesResponseType(typeof(CsvImportValidationResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> ValidateCustomersImport(
        [FromBody] CsvImportValidationRequest<CustomerCsvRow> request,
        CancellationToken cancellationToken = default)
    {
        return Ok(await _customerService.ValidateImportAsync(request, cancellationToken));
    }

    [Authorize(Roles = nameof(UserRole.ZoneAdmin))]
    [HttpPost("import/csv")]
    [ProducesResponseType(typeof(CsvImportResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> ImportCustomersCsv(
        [FromBody] CsvImportValidationRequest<CustomerCsvRow> request,
        CancellationToken cancellationToken = default)
    {
        return Ok(await _customerService.ImportCsvAsync(request, cancellationToken));
    }

    [Authorize(Roles = nameof(UserRole.ZoneAdmin))]
    [HttpPost("import")]
    [ProducesResponseType(typeof(BatchImportResultDto<CustomerDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ImportCustomers(
        [FromBody] BatchImportCustomersRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await _customerService.ImportCustomersAsync(request, cancellationToken);
        return Ok(result);
    }

    [Authorize(Policy = "ZoneOrEnterprise")]
    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(CustomerDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateCustomer(
        Guid id,
        [FromBody] UpdateCustomerRequest request,
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
        {
            return BadRequestProblem("Route parameter 'id' must be a non-empty GUID.");
        }

        var updated = await _customerService.UpdateCustomerAsync(id, request, cancellationToken);
        return Ok(updated);
    }

    [Authorize(Policy = "ZoneOrEnterprise")]
    [HttpPatch("{id:guid}/status")]
    [ProducesResponseType(typeof(CustomerDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetCustomerStatus(
        Guid id,
        [FromBody] SetCustomerStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
        {
            return BadRequestProblem("Route parameter 'id' must be a non-empty GUID.");
        }

        var updated = await _customerService.SetCustomerStatusAsync(id, request, cancellationToken);
        return Ok(updated);
    }
}
