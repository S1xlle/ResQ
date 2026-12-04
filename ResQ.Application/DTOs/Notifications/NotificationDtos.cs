namespace ResQ.Application.DTOs.Notifications;

public record NotificationResponse(int Id, string Message, string Type, bool IsRead, DateTime CreatedAt);

public record NotificationListResponse(int UnreadCount, IList<NotificationResponse> Items);
