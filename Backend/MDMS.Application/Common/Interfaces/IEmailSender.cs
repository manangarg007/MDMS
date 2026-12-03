using MDMS.Domain.Enums;

namespace MDMS.Application.Common.Interfaces;

public interface IEmailSender
{
    Task SendCredentialsEmailAsync(
        string toEmail,
        string recipientName,
        UserRole role,
        string? zoneName,
        string temporaryPassword,
        CancellationToken cancellationToken = default);
}
