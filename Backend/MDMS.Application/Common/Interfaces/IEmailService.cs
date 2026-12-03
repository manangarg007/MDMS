using MDMS.Application.Common.Models;
using MDMS.Application.DTOs;

namespace MDMS.Application.Common.Interfaces;

public interface IEmailService
{
    string BuildPasswordResetUrl(string rawToken);

    Task SendCredentialsEmailAsync(
        string toEmail,
        string userName,
        string temporaryPassword,
        CancellationToken cancellationToken = default);

    Task SendPasswordResetEmailAsync(
        string toEmail,
        string userName,
        string resetUrl,
        CancellationToken cancellationToken = default);

    Task<PagedResult<MailMessageDto>> GetMailMessagesAsync(
        string? toEmail = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default);

    Task<MailMessageDto?> MarkMailAsReadAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> DeleteMailMessageAsync(Guid id, CancellationToken cancellationToken = default);
}
