namespace MDMS.Web.Models.Api;

public sealed record UnreadNotificationCountApiDto(int UnreadCount);

public sealed record MarkAllNotificationsReadApiDto(int UpdatedCount);
