using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;

namespace MDMS.Application.Common.Interfaces;

public interface IEmailService
{
    string BuildPasswordResetUrl(string rawToken);

    Task SendAccountSetupEmailAsync(
        string toEmail,
        string userName,
        string setupToken,
        CancellationToken cancellationToken = default);

    Task SendPasswordResetEmailAsync(
        string toEmail,
        string userName,
        string resetUrl,
        CancellationToken cancellationToken = default);

    Task SendNotificationEmailAsync(
        string toEmail,
        string subject,
        string body,
        CancellationToken cancellationToken = default) =>
        Task.FromException(new NotSupportedException("Notification email delivery is not configured."));

    Task<PagedResult<MailMessageDto>> GetMailMessagesAsync(
        string? toEmail = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default);

    Task<MailMessageDto?> MarkMailAsReadAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> DeleteMailMessageAsync(Guid id, CancellationToken cancellationToken = default);
}
