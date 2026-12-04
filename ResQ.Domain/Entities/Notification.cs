namespace ResQ.Domain.Entities;

// Notifications table – messages shown to users (also sent live with SignalR).
public class Notification
{
    // PK.
    public int NotificationId { get; set; }

    // FK -> Users (who receives it).
    public string UserId { get; set; } = "";
    public ApplicationUser? User { get; set; }

    // The text.
    public string Message { get; set; } = "";

    // e.g. "NewIncident", "StatusChanged", "Assignment".
    public string NotificationType { get; set; } = "";

    // false until the user opens it.
    public bool IsRead { get; set; }

    // When it was created.
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
