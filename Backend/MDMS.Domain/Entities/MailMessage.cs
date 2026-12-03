using MDMS.Domain.Common;

namespace MDMS.Domain.Entities;

public sealed class MailMessage : BaseEntity
{
    public MailMessage()
    {
    }

    public MailMessage(Guid id)
    {
        Id = id;
    }

    public MailMessage(Guid id, DateTimeOffset createdAtUtc)
    {
        Id = id;
        CreatedAtUtc = createdAtUtc;
    }

    public string ToEmail { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string? ResetUrl { get; set; }
    public DateTimeOffset SentAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public bool IsRead { get; set; }
}
