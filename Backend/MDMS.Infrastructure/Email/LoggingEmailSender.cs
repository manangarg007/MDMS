using MDMS.Application.Common.Interfaces;
using MDMS.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace MDMS.Infrastructure.Email;

public sealed class LoggingEmailSender : IEmailSender
{
    private readonly ILogger<LoggingEmailSender> _logger;

    public LoggingEmailSender(ILogger<LoggingEmailSender> logger) => _logger = logger;

    public Task SendCredentialsEmailAsync(
        string toEmail,
        string recipientName,
        UserRole role,
        string? zoneName,
        string temporaryPassword,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation(
            "Credentials email queued for {RecipientEmail} ({RecipientName}, Role: {Role}, Zone: {ZoneName}).",
            toEmail,
            recipientName,
            role,
            zoneName ?? "N/A");

        return Task.CompletedTask;
    }
}
