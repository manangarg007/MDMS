using MDMS.Domain.Common;

namespace MDMS.Domain.Entities;

public sealed class UserNotificationPreference : BaseEntity
{
    public UserNotificationPreference()
    {
    }

    public UserNotificationPreference(Guid id)
    {
        Id = id;
    }

    public Guid UserId { get; set; }
    public bool EmailEnabled { get; set; } = true;
    public bool SmsEnabled { get; set; }

    public User User { get; set; } = null!;
}
