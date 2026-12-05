namespace MDMS.Application.Common.Interfaces;

public interface IAccountSetupService
{
    Task SendSetupLinkAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<bool> CompleteAsync(string token, string newPassword, CancellationToken cancellationToken = default);
}
