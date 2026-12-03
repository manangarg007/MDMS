using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using MDMS.Infrastructure.Email;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace MDMS.API.Controllers;

[Route("api/mails")]
public sealed class MailsController : ApiControllerBase
{
    private readonly IEmailService _emailService;
    private readonly IHostEnvironment _environment;
    private readonly EmailOptions _emailOptions;

    public MailsController(
        IEmailService emailService,
        IHostEnvironment environment,
        IOptions<EmailOptions> emailOptions)
    {
        _emailService = emailService;
        _environment = environment;
        _emailOptions = emailOptions.Value;
    }

    private bool IsMailboxEnabled =>
        _environment.IsDevelopment() ||
        string.Equals(_emailOptions.Mode, "Mailbox", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(_emailOptions.Mode, "Both", StringComparison.OrdinalIgnoreCase);

    [AllowAnonymous]
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<MailMessageDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetMails(
        [FromQuery] string? toEmail = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (!IsMailboxEnabled)
        {
            return NotFoundProblem("Dev mailbox is disabled.");
        }

        if (page < 1) return BadRequestProblem("Query parameter 'page' must be greater than or equal to 1.");
        if (pageSize < 1 || pageSize > PaginationBounds.MaxPageSize)
        {
            return BadRequestProblem($"Query parameter 'pageSize' must be between 1 and {PaginationBounds.MaxPageSize}.");
        }

        return Ok(await _emailService.GetMailMessagesAsync(toEmail, page, pageSize, cancellationToken));
    }

    [AllowAnonymous]
    [HttpPatch("{id:guid}/read")]
    [ProducesResponseType(typeof(MailMessageDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken cancellationToken = default)
    {
        if (!IsMailboxEnabled)
        {
            return NotFoundProblem("Dev mailbox is disabled.");
        }

        if (id == Guid.Empty) return BadRequestProblem("Route parameter 'id' must be a non-empty GUID.");
        var mail = await _emailService.MarkMailAsReadAsync(id, cancellationToken);
        return mail is null ? NotFoundProblem($"Mail '{id}' was not found.") : Ok(mail);
    }

    [AllowAnonymous]
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteMail(Guid id, CancellationToken cancellationToken = default)
    {
        if (!IsMailboxEnabled)
        {
            return NotFoundProblem("Dev mailbox is disabled.");
        }

        if (id == Guid.Empty) return BadRequestProblem("Route parameter 'id' must be a non-empty GUID.");
        var deleted = await _emailService.DeleteMailMessageAsync(id, cancellationToken);
        return deleted ? NoContent() : NotFoundProblem($"Mail '{id}' was not found.");
    }
}
