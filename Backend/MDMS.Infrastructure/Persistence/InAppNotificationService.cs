using MDMS.Application.Common.Interfaces;
using MDMS.Application.DTOs;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;

namespace MDMS.Infrastructure.Persistence;

internal sealed class InAppNotificationService(ApplicationDbContext db) : INotificationService
{
    public async Task NotifyAsync(NotificationRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var notification = new Notification
        {
            UserId = request.RecipientUserId,
            Type = request.Event switch
            {
                NotificationEvent.AlertCreated => NotificationType.HighConsumption,
                NotificationEvent.BillGenerated => NotificationType.BillGenerated,
                NotificationEvent.BillDueSoon or NotificationEvent.BillOverdue => NotificationType.PaymentDue,
                NotificationEvent.PaymentSucceeded => NotificationType.PaymentReceived,
                _ => throw new ArgumentOutOfRangeException(nameof(request), "Unsupported notification event.")
            },
            Title = request.Title,
            Message = request.Body
        };
        notification.Code = $"NT-{notification.Id.ToString("N")[..29]}";

        db.Notifications.Add(notification);
        await db.SaveChangesAsync(ct);
    }
}
