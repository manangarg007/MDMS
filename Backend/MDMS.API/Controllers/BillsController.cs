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

    public BillsController(IBillReadService service) => _service = service;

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
        CancellationToken cancellationToken = default)
    {
        var error = ValidatePaginationAndSorting(page, pageSize, sortDirection, sortBy, BillReadService.IsAllowedSortField);
        if (error is not null) return BadRequestProblem(error);
        if (status.HasValue && !Enum.IsDefined(status.Value)) return BadRequestProblem("Query parameter 'status' is invalid.");
        if (userId == Guid.Empty || meterId == Guid.Empty || zoneId == Guid.Empty)
            return BadRequestProblem("ID query parameters must not be empty GUIDs.");
        if (billingMonth is not null && !BillingMonthPattern.IsMatch(billingMonth))
            return BadRequestProblem("Query parameter 'billingMonth' must use YYYY-MM format.");

        return Ok(await _service.GetBillsAsync(
            new BillQueryParams(userId, meterId, status, billingMonth, page, pageSize, sortBy, sortDirection, zoneId, search),
            cancellationToken));
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(BillDetailsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetBill(Guid id, CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty) return BadRequestProblem("Route parameter 'id' must be a non-empty GUID.");
        var bill = await _service.GetBillByIdAsync(id, cancellationToken);
        return bill is null ? NotFoundProblem($"Bill '{id}' was not found.") : Ok(bill);
    }
}
