using System.Text.RegularExpressions;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using MDMS.Application.UseCases.Bills;
using MDMS.Domain.Enums;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[Route("api/bills")]
public sealed class BillsController : ApiControllerBase
{
    private static readonly Regex BillingMonthPattern = new("^\\d{4}-(0[1-9]|1[0-2])$", RegexOptions.Compiled);
    private readonly IBillReadService _service;
    private readonly IMeterReadService _meterReadService;
    private readonly ICurrentUser _currentUser;

    public BillsController(IBillReadService service, IMeterReadService meterReadService, ICurrentUser currentUser)
    {
        _service = service;
        _meterReadService = meterReadService;
        _currentUser = currentUser;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<BillDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetBills(
        [FromQuery] Guid? userId = null,
        [FromQuery] Guid? meterId = null,
        [FromQuery] Guid? zoneId = null,
        [FromQuery] BillStatus? status = null,
        [FromQuery] string? billingMonth = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 12,
        [FromQuery] string? sortBy = null,
        [FromQuery] string sortDirection = "desc",
        [FromQuery] DateOnly? fromDate = null,
        [FromQuery] DateOnly? toDate = null,
        CancellationToken cancellationToken = default)
    {
        var authError = EnsureScopedReadAuthorized();
        if (authError is not null) return authError;

        var effectiveUserId = userId;
        var effectiveZoneId = zoneId;
        if (_currentUser.Role == UserRole.EndUser)
        {
            if (userId.HasValue && userId != _currentUser.UserId)
                return ForbiddenProblem("End users can only view their own bills.");
            if (zoneId.HasValue)
                return ForbiddenProblem("End users cannot query bills by zone.");
            effectiveUserId = _currentUser.UserId;
        }
        else if (_currentUser.Role == UserRole.ZoneAdmin)
        {
            if (zoneId.HasValue && zoneId != _currentUser.ZoneId)
                return ForbiddenProblem("Zone administrators can only access data within their assigned zone.");
            effectiveZoneId = _currentUser.ZoneId;
        }

        var error = ValidatePaginationAndSorting(page, pageSize, sortDirection, sortBy, BillReadService.IsAllowedSortField);
        if (error is not null) return BadRequestProblem(error);
        if (status.HasValue && !Enum.IsDefined(status.Value)) return BadRequestProblem("Query parameter 'status' is invalid.");
        if (userId == Guid.Empty || meterId == Guid.Empty || zoneId == Guid.Empty)
            return BadRequestProblem("ID query parameters must not be empty GUIDs.");
        if (billingMonth is not null && !BillingMonthPattern.IsMatch(billingMonth))
            return BadRequestProblem("Query parameter 'billingMonth' must use YYYY-MM format.");
        if (fromDate.HasValue && toDate.HasValue && fromDate.Value > toDate.Value)
            return BadRequestProblem("Query parameter 'fromDate' must be earlier than or equal to 'toDate'.");

        return Ok(await _service.GetBillsAsync(
            new BillQueryParams(effectiveUserId, meterId, status, billingMonth, page, pageSize, sortBy, sortDirection, effectiveZoneId, search, fromDate, toDate),
            cancellationToken));
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(BillDetailsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetBill(Guid id, CancellationToken cancellationToken = default)
    {
        var authError = EnsureScopedReadAuthorized();
        if (authError is not null) return authError;

        if (id == Guid.Empty) return BadRequestProblem("Route parameter 'id' must be a non-empty GUID.");
        var bill = await _service.GetBillByIdAsync(id, cancellationToken);
        if (bill is null) return NotFoundProblem($"Bill '{id}' was not found.");

        if (_currentUser.Role == UserRole.EndUser && bill.UserId != _currentUser.UserId)
        {
            return ForbiddenProblem("End users can only view their own bills.");
        }

        if (_currentUser.Role == UserRole.ZoneAdmin)
        {
            var meter = await _meterReadService.GetMeterByIdAsync(bill.MeterId, cancellationToken);
            if (meter is null || meter.ZoneId != _currentUser.ZoneId)
            {
                return ForbiddenProblem("Zone administrators can only view bills within their assigned zone.");
            }
        }

        return Ok(bill);
    }

    private IActionResult? EnsureScopedReadAuthorized()
    {
        if (!_currentUser.IsAuthenticated) return UnauthorizedProblem();

        return _currentUser.Role switch
        {
            UserRole.EndUser when _currentUser.UserId is Guid userId && userId != Guid.Empty => null,
            UserRole.ZoneAdmin when _currentUser.ZoneId is Guid zoneId && zoneId != Guid.Empty => null,
            UserRole.EnterpriseAdmin => null,
            _ => ForbiddenProblem()
        };
    }
}
