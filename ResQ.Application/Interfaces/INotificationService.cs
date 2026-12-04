using ResQ.Application.DTOs.Notifications;

namespace ResQ.Application.Interfaces;

public interface INotificationService
{
    Task<NotificationListResponse> GetMyAsync(string userId);
    Task<bool> MarkReadAsync(int id, string userId);
    Task<int> MarkAllReadAsync(string userId);
}
