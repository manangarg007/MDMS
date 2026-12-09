namespace MDMS.Application.DTOs;

/// <summary>Events that application workflows can publish to the notification service.</summary>
public enum NotificationEvent
{
    /// <summary>Sent by the alert engine when it creates an alert.</summary>
    AlertCreated = 1,

    /// <summary>Sent by billing when it creates a bill.</summary>
    BillGenerated = 2,

    /// <summary>Sent by billing when an unpaid bill is approaching its due date.</summary>
    BillDueSoon = 3,

    /// <summary>Sent by billing when an unpaid bill becomes overdue.</summary>
    BillOverdue = 4,

    /// <summary>Sent by payments after a successful payment has been recorded.</summary>
    PaymentSucceeded = 5
}

/// <summary>An in-app notification request for one recipient and one source record.</summary>
/// <param name="RecipientUserId">The user ID selected by the calling workflow.</param>
/// <param name="Event">The application event that produced the notification.</param>
/// <param name="ReferenceType">The kind of source record, such as Alert, Bill, or PaymentTransaction.</param>
/// <param name="ReferenceId">The ID of the source record.</param>
/// <param name="Title">The notification title.</param>
/// <param name="Body">The notification message.</param>
public sealed record NotificationRequest(
    Guid RecipientUserId,
    NotificationEvent Event,
    string ReferenceType,
    Guid ReferenceId,
    string Title,
    string Body);
