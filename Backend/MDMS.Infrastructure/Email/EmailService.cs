using System.Net;
using System.Net.Mail;
using MDMS.Application.Common.Interfaces;
using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Http;
using DomainMailMessage = MDMS.Domain.Entities.MailMessage;
using NetMailAddress = System.Net.Mail.MailAddress;
using NetMailMessage = System.Net.Mail.MailMessage;

namespace MDMS.Infrastructure.Email;

public sealed class EmailService : IEmailService
{
    private readonly IApplicationDbContext _db;
    private readonly IAsyncQueryableExecutor _executor;
    private readonly EmailOptions _options;
    private readonly ILogger<EmailService> _logger;
    private readonly IHostEnvironment _environment;
    private readonly IHttpContextAccessor? _httpContextAccessor;

    public EmailService(
        IApplicationDbContext db,
        IAsyncQueryableExecutor executor,
        IOptions<EmailOptions> options,
        ILogger<EmailService> logger,
        IHostEnvironment environment,
        IHttpContextAccessor? httpContextAccessor = null)
    {
        _db = db;
        _executor = executor;
        _options = options.Value;
        _logger = logger;
        _environment = environment;
        _httpContextAccessor = httpContextAccessor;
    }

    public string BuildPasswordResetUrl(string rawToken)
    {
        var baseUrl = GetFrontendBaseUrl();
        return $"{baseUrl}/reset-password/{Uri.EscapeDataString(rawToken)}";
    }

    public Task SendAccountSetupEmailAsync(
        string toEmail,
        string userName,
        string setupToken,
        CancellationToken cancellationToken = default)
    {
        var baseUrl = GetFrontendBaseUrl();
        var setupUrl = $"{baseUrl}/setup-password#{setupToken}";
        const string subject = "Welcome to MDMS - Set up your account";
        var body =
            $"Hello {userName},\n\n" +
            $"Login email: {toEmail}\n\n" +
            $"Open this single-use link within 24 hours to set your password:\n{setupUrl}";

        return DispatchAsync(toEmail, subject, body, "account-setup", cancellationToken);
    }

    private string GetFrontendBaseUrl()
    {
        var frontend = _httpContextAccessor?.HttpContext?.Request.Headers["X-MDMS-Frontend"].ToString();
        if (string.Equals(frontend, "Razor", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(_options.RazorAppBaseUrl))
            {
                throw new InvalidOperationException("Email:RazorAppBaseUrl must be configured for Razor email links.");
            }

            return _options.RazorAppBaseUrl.TrimEnd('/');
        }

        return (_options.AppBaseUrl ?? "http://localhost:5173").TrimEnd('/');
    }

    public Task SendPasswordResetEmailAsync(
        string toEmail,
        string userName,
        string resetUrl,
        CancellationToken cancellationToken = default)
    {
        var subject = "MDMS Password Reset Request";
        var body =
            $"Hello {userName},\n\n" +
            "We received a request to reset your MDMS password.\n" +
            "Open the link below within 30 minutes to choose a new password:\n" +
            $"{resetUrl}\n\n" +
            "If you did not request this, you can safely ignore this email.";

        return DispatchAsync(toEmail, subject, body, "password-reset", cancellationToken);
    }

    public Task SendNotificationEmailAsync(
        string toEmail,
        string subject,
        string body,
        CancellationToken cancellationToken = default) =>
        DispatchAsync(toEmail, subject, body, "notification", cancellationToken);

    public async Task<PagedResult<MailMessageDto>> GetMailMessagesAsync(
        string? toEmail = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var (clampedPage, clampedSize) = PaginationBounds.Clamp(page, pageSize);
        var query = _db.MailMessages;

        if (!string.IsNullOrWhiteSpace(toEmail))
        {
            var normalized = toEmail.Trim().ToLowerInvariant();
            query = query.Where(m => m.ToEmail.ToLower() == normalized);
        }

        var totalCount = await _executor.CountAsync(query, cancellationToken);
        var items = await _executor.ToListAsync(
            query
                .OrderByDescending(m => m.SentAtUtc)
                .Skip((clampedPage - 1) * clampedSize)
                .Take(clampedSize)
                .Select(m => new MailMessageDto(
                    m.Id,
                    m.ToEmail,
                    m.Subject,
                    m.Body,
                    m.Type,
                    m.ResetUrl,
                    m.SentAtUtc,
                    m.IsRead)),
            cancellationToken);

        return new PagedResult<MailMessageDto>(items, totalCount, clampedPage, clampedSize);
    }

    public async Task<MailMessageDto?> MarkMailAsReadAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var mail = await _executor.FirstOrDefaultAsync(
            _db.MailMessages.Where(m => m.Id == id),
            cancellationToken);

        if (mail is null)
        {
            return null;
        }

        if (!mail.IsRead)
        {
            mail.IsRead = true;
            _db.UpdateEntity(mail);
            await _db.SaveChangesAsync(cancellationToken);
        }

        return new MailMessageDto(
            mail.Id,
            mail.ToEmail,
            mail.Subject,
            mail.Body,
            mail.Type,
            mail.ResetUrl,
            mail.SentAtUtc,
            mail.IsRead);
    }

    public async Task<bool> DeleteMailMessageAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var mail = await _executor.FirstOrDefaultAsync(
            _db.MailMessages.Where(m => m.Id == id),
            cancellationToken);

        if (mail is null)
        {
            return false;
        }

        _db.RemoveEntity(mail);
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private async Task DispatchAsync(
        string toEmail,
        string subject,
        string body,
        string type,
        CancellationToken cancellationToken)
    {
        var mode = (_options.Mode ?? "Mailbox").Trim();
        var saveMailbox = mode.Equals("Mailbox", StringComparison.OrdinalIgnoreCase) ||
                          mode.Equals("Both", StringComparison.OrdinalIgnoreCase);
        var sendSmtp = mode.Equals("Smtp", StringComparison.OrdinalIgnoreCase) ||
                       mode.Equals("Both", StringComparison.OrdinalIgnoreCase);

        if (saveMailbox && _environment.IsDevelopment())
        {
            var now = DateTimeOffset.UtcNow;
            var preview = new DomainMailMessage(Guid.NewGuid(), now)
            {
                ToEmail = toEmail,
                Subject = subject,
                Body = "Sensitive content was redacted from this preview.",
                Type = type,
                SentAtUtc = now,
                IsRead = false
            };

            _db.AddEntity(preview);
            await _db.SaveChangesAsync(cancellationToken);
        }

        if (sendSmtp)
        {
            await SendViaSmtpAsync(toEmail, subject, body, cancellationToken);
        }
    }

    private async Task SendViaSmtpAsync(
        string toEmail,
        string subject,
        string body,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.SmtpHost))
        {
            throw new InvalidOperationException("Email:SmtpHost must be configured when SMTP mode is enabled.");
        }

        using var message = new NetMailMessage
        {
            From = new NetMailAddress(_options.FromAddress, _options.FromName),
            Subject = subject,
            Body = body,
            IsBodyHtml = false
        };
        message.To.Add(toEmail);

        using var client = new SmtpClient(_options.SmtpHost, _options.SmtpPort)
        {
            EnableSsl = _options.EnableSsl
        };

        if (!string.IsNullOrWhiteSpace(_options.SmtpUsername))
        {
            client.Credentials = new NetworkCredential(_options.SmtpUsername, _options.SmtpPassword);
        }

        await client.SendMailAsync(message, cancellationToken);
        _logger.LogInformation("Sent email via SMTP to {Recipient}.", toEmail);
    }
}
