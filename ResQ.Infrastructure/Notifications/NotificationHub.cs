using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using ResQ.Infrastructure.Data;

namespace ResQ.Infrastructure.Notifications;

// Live notifications (SignalR). The browser connects to /hubs/notifications with its JWT.
// Groups: "admins", "user-{id}", "team-{teamId}" – so each message goes only to the right people.
[Authorize]
public class NotificationHub : Hub
{
    private readonly ResQDbContext _db;
    public NotificationHub(ResQDbContext db) => _db = db;

    public static string UserGroup(string userId) => "user-" + userId;
    public static string TeamGroup(int teamId) => "team-" + teamId;
    public const string AdminsGroup = "admins";

    public override async Task OnConnectedAsync()
    {
        var userId = Context.User?.FindFirst("sub")?.Value;
        if (userId is not null)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, UserGroup(userId));
            if (Context.User!.IsInRole(Roles.Admin))
                await Groups.AddToGroupAsync(Context.ConnectionId, AdminsGroup);
            if (Context.User.IsInRole(Roles.ResponseTeam))
                foreach (var teamId in await _db.TeamMembers.Where(m => m.UserId == userId).Select(m => m.TeamId).ToListAsync())
                    await Groups.AddToGroupAsync(Context.ConnectionId, TeamGroup(teamId));
        }
        await base.OnConnectedAsync();
    }
}
