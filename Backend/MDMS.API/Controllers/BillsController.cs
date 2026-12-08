using System.Text.RegularExpressions;
using MDMS.API.Reports;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using MDMS.Application.UseCases.Bills;
using MDMS.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[Route("api/bills")]
public sealed class BillsController : ApiControllerBase
{
    private static readonly Regex BillingMonthPattern = new("^\\d{4}-(0[1-9]|1[0-2])$", RegexOptions.Compiled);
    private readonly IBillReadService _service;
    private readonly IMeterReadService _meterReadService;
    private readonly ICurrentUser _currentUser;
    private readonly IBillService? _billService;

    public BillsController(
        IBillReadService service,
        IMeterReadService meterReadService,
        ICurrentUser currentUser,
        IBillService? billService = null)
    {
        _service = service;
        _meterReadService = meterReadService;
        _currentUser = currentUser;
        _billService = billService;
    }

    [Authorize(Policy = "ZoneOrEnterprise")]
    [HttpPost("/api/billing/generate")]
    [ProducesResponseType(typeof(BillDetailsDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GenerateBill(
        [FromBody] GenerateBillRequest? request,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUser.IsAuthenticated)
        {
            return UnauthorizedProblem();
        }

        if (_currentUser.Role == UserRole.ZoneAdmin)
        {
            if (!_currentUser.ZoneId.HasValue || _currentUser.ZoneId.Value == Guid.Empty)
            {
                return ForbiddenProblem("Zone administrator account is not assigned to a zone.");
            }
        }
        else if (_currentUser.Role != UserRole.EnterpriseAdmin)
        {
            return ForbiddenProblem("Only Zone or Enterprise administrators can generate bills.");
        }

        if (request is null)
        {
            return BadRequestProblem("Bill generation payload is required.");
        }

        if (_billService is null)
        {
            throw new InvalidOperationException("Bill generation service is not configured.");
        }

        var created = await _billService.GenerateBillAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetBill), new { id = created.Id }, created);
    }

    [HttpGet("/api/billing/tariff")]
    [ProducesResponseType(typeof(TariffDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetActiveTariff(CancellationToken cancellationToken = default)
    {
        var authError = EnsureScopedReadAuthorized();
        if (authError is not null) return authError;

        return Ok(await _service.GetActiveTariffAsync(cancellationToken));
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
        var (bill, _, error) = await GetScopedBillAsync(id, includeMeter: false, cancellationToken);
        return error ?? Ok(bill);
    }

    [HttpGet("{id:guid}/pdf")]
    public async Task<IActionResult> GetBillPdf(Guid id, CancellationToken cancellationToken = default)
    {
        var (bill, meter, error) = await GetScopedBillAsync(id, includeMeter: true, cancellationToken);
        if (error is not null) return error;

        return File(ReportDocuments.BillPdf(bill!, meter!, DateTimeOffset.UtcNow),
            "application/pdf", $"bill-{id:D}.pdf");
    }

    private async Task<(BillDetailsDto? Bill, MeterDetailsDto? Meter, IActionResult? Error)> GetScopedBillAsync(
        Guid id, bool includeMeter, CancellationToken cancellationToken)
    {
        var authError = EnsureScopedReadAuthorized();
        if (authError is not null) return (null, null, authError);

        if (id == Guid.Empty) return (null, null, BadRequestProblem("Route parameter 'id' must be a non-empty GUID."));
        var bill = await _service.GetBillByIdAsync(id, cancellationToken);
        if (bill is null) return (null, null, NotFoundProblem($"Bill '{id}' was not found."));

        if (_currentUser.Role == UserRole.EndUser && bill.UserId != _currentUser.UserId)
        {
            return (null, null, ForbiddenProblem("End users can only view their own bills."));
        }

        MeterDetailsDto? meter = null;
        if (includeMeter || _currentUser.Role == UserRole.ZoneAdmin)
            meter = await _meterReadService.GetMeterByIdAsync(bill.MeterId, cancellationToken);

        if (_currentUser.Role == UserRole.ZoneAdmin)
        {
            if (meter is null || meter.ZoneId != _currentUser.ZoneId)
            {
                return (null, null, ForbiddenProblem("Zone administrators can only view bills within their assigned zone."));
            }
        }

        if (includeMeter && meter is null)
            return (null, null, NotFoundProblem("The bill's meter was not found."));

        return (bill, meter, null);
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
