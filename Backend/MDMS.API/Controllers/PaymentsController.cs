using System.Collections.Generic;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.DTOs;
using MDMS.API.Reports;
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
    [HttpPost("bills/{billId:guid}/payments/razorpay/order")]
    [ProducesResponseType(typeof(RazorpayCheckoutOrderDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CreateRazorpayOrder(
        Guid billId,
        [FromBody] CreateRazorpayOrderRequest? request,
        CancellationToken cancellationToken = default)
    {
        if (billId == Guid.Empty)
        {
            return BadRequestProblem("Route parameter 'billId' must be a non-empty GUID.");
        }

        if (request is null)
        {
            return BadRequestProblem("Razorpay order payload is required.");
        }

        return Ok(await _paymentService.CreateRazorpayOrderAsync(billId, request, cancellationToken));
    }

    [Authorize(Policy = "EndUserOnly")]
    [HttpPost("payments/razorpay/verify")]
    [ProducesResponseType(typeof(RazorpayPaymentResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> VerifyRazorpayPayment(
        [FromBody] VerifyRazorpayPaymentRequest? request,
        CancellationToken cancellationToken = default)
    {
        if (request is null) return BadRequestProblem("Razorpay verification payload is required.");
        return Ok(await _paymentService.VerifyRazorpayPaymentAsync(request, cancellationToken));
    }

    [Authorize(Policy = "EndUserOnly")]
    [HttpPost("payments/razorpay/failure")]
    [ProducesResponseType(typeof(RazorpayPaymentResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RecordRazorpayFailure(
        [FromBody] RecordRazorpayFailureRequest? request,
        CancellationToken cancellationToken = default)
    {
        if (request is null) return BadRequestProblem("Razorpay failure payload is required.");
        return Ok(await _paymentService.RecordRazorpayFailureAsync(request, cancellationToken));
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

    [Authorize(Policy = "EndUserOnly")]
    [HttpGet("payments/{transactionId:guid}/receipt")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DownloadReceipt(
        Guid transactionId,
        CancellationToken cancellationToken = default)
    {
        if (transactionId == Guid.Empty)
        {
            return BadRequestProblem("Route parameter 'transactionId' must be a non-empty GUID.");
        }

        var payment = await _paymentService.GetPaymentForReceiptAsync(transactionId, cancellationToken);
        if (payment is null)
        {
            return NotFoundProblem("Successful payment receipt was not found.");
        }

        return File(
            ReportDocuments.PaymentReceiptPdf(payment, DateTimeOffset.UtcNow),
            "application/pdf",
            $"payment-receipt-{transactionId:D}.pdf");
    }
}
