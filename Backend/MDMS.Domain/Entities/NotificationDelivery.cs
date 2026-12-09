using MDMS.Domain.Common;

namespace MDMS.Domain.Entities;

/// <summary>Records a notification channel delivery, including simulated SMS.</summary>
public sealed class NotificationDelivery : BaseEntity
{
    public Guid NotificationId { get; set; }
    public string Channel { get; set; } = string.Empty;
    public string Recipient { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public DateTimeOffset SentAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public Notification Notification { get; set; } = null!;
}
