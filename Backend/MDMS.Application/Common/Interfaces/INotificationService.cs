using MDMS.Application.DTOs;

namespace MDMS.Application.Common.Interfaces;

/// <summary>Records application notifications produced by the alert engine, billing, and payments.</summary>
public interface INotificationService
{
    /// <summary>Records a notification for the recipient and source identified by the caller.</summary>
    Task NotifyAsync(NotificationRequest request, CancellationToken ct);
}
