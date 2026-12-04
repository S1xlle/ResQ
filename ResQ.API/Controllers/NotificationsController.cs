using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ResQ.Application.Interfaces;

namespace ResQ.API.Controllers;

// My notifications (the bell). Live updates come through SignalR: /hubs/notifications
[ApiController]
[Route("api/notifications")]
[Authorize]
public class NotificationsController : ControllerBase
{
    private readonly INotificationService _notifications;
    public NotificationsController(INotificationService notifications) => _notifications = notifications;

    private string UserId => User.FindFirst("sub")!.Value;

    // GET /api/notifications – my last 50 + how many are unread.
    [HttpGet]
    public async Task<IActionResult> Get() => Ok(await _notifications.GetMyAsync(UserId));

    // PATCH /api/notifications/{id}/read
    [HttpPatch("{id:int}/read")]
    public async Task<IActionResult> Read(int id) =>
        await _notifications.MarkReadAsync(id, UserId) ? NoContent() : NotFound(new { message = "Notification not found." });

    // PATCH /api/notifications/read-all
    [HttpPatch("read-all")]
    public async Task<IActionResult> ReadAll() => Ok(new { marked = await _notifications.MarkAllReadAsync(UserId) });
}
