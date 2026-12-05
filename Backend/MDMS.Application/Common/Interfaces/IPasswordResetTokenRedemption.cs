namespace MDMS.Application.Common.Interfaces;

public interface IPasswordResetTokenRedemption
{
    Task<bool> TryMarkUsedAsync(
        string tokenHash,
        DateTimeOffset usedAtUtc,
        CancellationToken cancellationToken = default);
}
