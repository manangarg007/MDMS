using MDMS.Application.Common.Interfaces;
using MDMS.Application.DTOs;
using MDMS.Domain.Entities;
using MDMS.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace MDMS.Infrastructure.Persistence;

public sealed class NotificationDispatcher(
    IApplicationDbContext db,
    IAsyncQueryableExecutor executor,
    IEmailService email,
    ILogger<NotificationDispatcher> logger) : INotificationService
{
    public async Task NotifyAsync(NotificationRequest request, CancellationToken ct)
    {
        try
        {
            await DispatchAsync(request, ct);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Notification dispatch failed for event {Event} reference {ReferenceId}.",
                request.Event, request.ReferenceId);
        }
    }

    private async Task DispatchAsync(NotificationRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.RecipientUserId == Guid.Empty || request.ReferenceId == Guid.Empty)
            throw new ArgumentException("Notification recipients and references must be non-empty.", nameof(request));

        var recipient = await executor.FirstOrDefaultAsync(db.Users
            .Where(user => user.Id == request.RecipientUserId)
            .Select(user => new Recipient(
                user.Id, user.Email, user.Phone, user.Status,
                user.NotificationPreference != null && user.NotificationPreference.EmailEnabled,
                user.NotificationPreference != null && user.NotificationPreference.SmsEnabled)), ct);
        if (recipient is null || recipient.Status != UserStatus.Active)
            return;

        var eventName = request.Event.ToString();
        var notification = await executor.FirstOrDefaultAsync(db.Notifications.Where(item =>
            item.UserId == request.RecipientUserId && item.EventName == eventName &&
            item.ReferenceType == request.ReferenceType && item.ReferenceId == request.ReferenceId), ct);

        if (notification is null)
        {
            notification = new Notification
            {
                UserId = request.RecipientUserId,
                EventName = eventName,
                ReferenceType = request.ReferenceType,
                ReferenceId = request.ReferenceId,
                Type = ToNotificationType(request.Event),
                Title = request.Title,
                Message = request.Body,
                Code = $"NT-{Guid.NewGuid():N}"[..32]
            };
            db.AddEntity(notification);
            await db.SaveChangesAsync(ct);
        }

        await DispatchChannelsAsync(notification, recipient, ct);

        if (request.Event == NotificationEvent.AlertCreated)
            await NotifyZoneAdminAsync(request, ct);
    }

    private async Task DispatchChannelsAsync(Notification notification, Recipient recipient, CancellationToken ct)
    {
        if (recipient.EmailEnabled && !string.IsNullOrWhiteSpace(recipient.Email) &&
            !await HasDeliveryAsync(notification.Id, "Email", ct))
        {
            try
            {
                await email.SendNotificationEmailAsync(recipient.Email, notification.Title, notification.Message, ct);
                await AddDeliveryAsync(notification, "Email", recipient.Email, ct);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogWarning(exception, "Notification email delivery failed for user {UserId}.", recipient.Id);
            }
        }

        var phone = recipient.Phone;
        if (recipient.SmsEnabled && !string.IsNullOrWhiteSpace(phone) &&
            !await HasDeliveryAsync(notification.Id, "SMS", ct))
        {
            await AddDeliveryAsync(notification, "SMS", phone, ct);
            logger.LogInformation("Simulated SMS notification {NotificationId} for user {UserId}.", notification.Id, recipient.Id);
        }
    }

    private async Task NotifyZoneAdminAsync(NotificationRequest request, CancellationToken ct)
    {
        var alert = await executor.FirstOrDefaultAsync(db.Alerts.Where(item => item.Id == request.ReferenceId), ct);
        if (alert is null || alert.Severity != AlertSeverity.Critical)
            return;

        var zoneAdminId = await executor.FirstOrDefaultAsync(db.Users
            .Where(user => user.Role == UserRole.ZoneAdmin && user.ZoneId == alert.ZoneId && user.Status == UserStatus.Active)
            .Select(user => (Guid?)user.Id), ct);
        if (!zoneAdminId.HasValue || zoneAdminId.Value == request.RecipientUserId)
            return;

        var zoneAdminRequest = request with { RecipientUserId = zoneAdminId.Value };
        await NotifyAsync(zoneAdminRequest, ct);
    }

    private async Task<bool> HasDeliveryAsync(Guid notificationId, string channel, CancellationToken ct) =>
        await executor.AnyAsync(db.NotificationDeliveries.Where(delivery =>
            delivery.NotificationId == notificationId && delivery.Channel == channel), ct);

    private async Task AddDeliveryAsync(Notification notification, string channel, string recipient, CancellationToken ct)
    {
        db.AddEntity(new NotificationDelivery
        {
            NotificationId = notification.Id,
            Channel = channel,
            Recipient = recipient,
            Body = notification.Message,
            SentAtUtc = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(ct);
    }

    private static NotificationType ToNotificationType(NotificationEvent notificationEvent) => notificationEvent switch
    {
        NotificationEvent.AlertCreated => NotificationType.HighConsumption,
        NotificationEvent.BillGenerated => NotificationType.BillGenerated,
        NotificationEvent.BillDueSoon or NotificationEvent.BillOverdue => NotificationType.PaymentDue,
        NotificationEvent.PaymentSucceeded => NotificationType.PaymentReceived,
        _ => throw new ArgumentOutOfRangeException(nameof(notificationEvent))
    };

    private sealed record Recipient(
        Guid Id,
        string Email,
        string? Phone,
        UserStatus Status,
        bool EmailEnabled,
        bool SmsEnabled);
}
