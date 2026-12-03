using MDMS.Domain.Common;

namespace MDMS.Domain.Entities;

public sealed class PasswordResetToken : BaseEntity
{
    public PasswordResetToken()
    {
    }

    public PasswordResetToken(Guid id)
    {
        Id = id;
    }

    public PasswordResetToken(Guid id, DateTimeOffset createdAtUtc)
    {
        Id = id;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid UserId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAtUtc { get; set; }
    public DateTimeOffset? UsedAtUtc { get; set; }

    public User? User { get; set; }

    public bool IsUsed => UsedAtUtc.HasValue;

    public bool IsExpired(DateTimeOffset utcNow) => utcNow >= ExpiresAtUtc;
}
