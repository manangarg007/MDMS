using MDMS.Domain.Common;

namespace MDMS.Domain.Entities;

public sealed class RefreshToken : BaseEntity
{
    public RefreshToken() { }

    public Guid UserId { get; set; }
    public Guid FamilyId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAtUtc { get; set; }
    public bool IsPersistent { get; set; }
    public DateTimeOffset? RevokedAtUtc { get; set; }
    public User? User { get; set; }
}
