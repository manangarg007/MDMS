using MDMS.Domain.Common;
using MDMS.Domain.Enums;

namespace MDMS.Domain.Entities;

public sealed class AuditLog : BaseEntity
{
    public AuditLog()
    {
    }

    public AuditLog(Guid id)
    {
        Id = id;
    }

    public string Code { get; set; } = string.Empty;
    public DateTimeOffset TimestampUtc { get; set; } = DateTimeOffset.UtcNow;
    public Guid? UserId { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string Resource { get; set; } = string.Empty;
    public string? ResourceId { get; set; }
    public AuditLogStatus Status { get; set; } = AuditLogStatus.Success;
    public string? Details { get; set; }

    public User? User { get; set; }
}
