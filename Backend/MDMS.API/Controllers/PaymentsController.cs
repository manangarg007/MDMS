using System.Collections.Generic;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[Route("api")]
public sealed class PaymentsController : ApiControllerBase
{
    private readonly IPaymentService _paymentService;

    public PaymentsController(IPaymentService paymentService)
    {
        _paymentService = paymentService;
    }

    [Authorize(Policy = "EndUserOnly")]
    [HttpPost("bills/{billId:guid}/payments/mock")]
    [ProducesResponseType(typeof(MockPaymentResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AttemptMockPayment(
        Guid billId,
        [FromBody] AttemptMockPaymentRequest? request,
        CancellationToken cancellationToken = default)
    {
        if (billId == Guid.Empty)
        {
            return BadRequestProblem("Route parameter 'billId' must be a non-empty GUID.");
        }

        if (request is null)
        {
            return BadRequestProblem("Mock payment payload is required.");
        }

        return Ok(await _paymentService.AttemptMockPaymentAsync(billId, request, cancellationToken));
    }

    [Authorize(Policy = "EndUserOnly")]
    [HttpGet("bills/{billId:guid}/payments")]
    [ProducesResponseType(typeof(IReadOnlyList<PaymentTransactionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetBillPayments(
        Guid billId,
        CancellationToken cancellationToken = default)
    {
        if (billId == Guid.Empty)
        {
            return BadRequestProblem("Route parameter 'billId' must be a non-empty GUID.");
        }

        return Ok(await _paymentService.GetBillPaymentsAsync(billId, cancellationToken));
    }

    [Authorize(Policy = "EndUserOnly")]
    [HttpGet("payments")]
    [ProducesResponseType(typeof(IReadOnlyList<PaymentTransactionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetMyPayments(CancellationToken cancellationToken = default) =>
        Ok(await _paymentService.GetUserPaymentsAsync(cancellationToken));
}
