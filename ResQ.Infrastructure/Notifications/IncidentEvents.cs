using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ResQ.Application.DTOs.Notifications;
using ResQ.Application.Interfaces;
using ResQ.Domain.Entities;
using ResQ.Infrastructure.Data;

namespace ResQ.Infrastructure.Notifications;

// What happens after an event: save a notification, push it live (SignalR), and send an email.
// Everything is inside try/catch – a notification problem never breaks the user's action.
public class IncidentEvents : IIncidentEvents, INotificationService
{
    private readonly ResQDbContext _db;
    private readonly IHubContext<NotificationHub> _hub;
    private readonly IEmailService _email;
    private readonly UserManager<ApplicationUser> _users;
    private readonly ILogger<IncidentEvents> _logger;

    public IncidentEvents(ResQDbContext db, IHubContext<NotificationHub> hub, IEmailService email,
        UserManager<ApplicationUser> users, ILogger<IncidentEvents> logger)
    {
        _db = db;
        _hub = hub;
        _email = email;
        _users = users;
        _logger = logger;
    }

    // ---------------- events ----------------

    public Task IncidentSubmittedAsync(int incidentId) => Safe(async () =>
    {
        var i = await LoadAsync(incidentId);
        if (i is null) return;

        // Admins: notification + live bell.
        var admins = await _users.GetUsersInRoleAsync(Roles.Admin);
        await NotifyAsync(admins.Select(a => a.Id), $"New incident {i.ReferenceNumber}: {i.Title}", "NewIncident");
        await _hub.Clients.Group(NotificationHub.AdminsGroup).SendAsync("incidentChanged", new { incidentId, i.ReferenceNumber });

        // Citizen: confirmation email.
        await EmailAsync(i.ReportedByUser, $"ResQ – report received ({i.ReferenceNumber})",
            $"<p>Thank you, we received your report <b>{E(i.Title)}</b>.</p><p>Reference number: <b>{i.ReferenceNumber}</b></p><p>You can follow it in My Reports.</p>");
    });

    public Task StatusChangedAsync(int incidentId, string newStatus) => Safe(async () =>
    {
        var i = await LoadAsync(incidentId);
        if (i is null) return;

        await NotifyAsync(new[] { i.ReportedByUserId }, $"Your incident {i.ReferenceNumber} is now {newStatus}.", "StatusChanged");
        await _hub.Clients.Group(NotificationHub.AdminsGroup).SendAsync("incidentChanged", new { incidentId, i.ReferenceNumber, status = newStatus });

        var subject = newStatus is "Resolved" ? $"ResQ – your incident was resolved ({i.ReferenceNumber})" : $"ResQ – status update ({i.ReferenceNumber})";
        var extra = newStatus is "Resolved" ? "<p>The response team finished the work. Thank you for helping your community!</p>" : "";
        await EmailAsync(i.ReportedByUser, subject,
            $"<p>Your incident <b>{E(i.Title)}</b> ({i.ReferenceNumber}) is now <b>{E(newStatus)}</b>.</p>{extra}");
    });

    public Task TeamAssignedAsync(int incidentId, int teamId) => Safe(async () =>
    {
        var i = await LoadAsync(incidentId);
        var team = await _db.ResponseTeams.Include(t => t.Members).ThenInclude(m => m.User).FirstOrDefaultAsync(t => t.TeamId == teamId);
        if (i is null || team is null) return;

        var message = $"New assignment for {team.TeamName}: {i.ReferenceNumber} – {i.Title}";
        await NotifyAsync(team.Members.Select(m => m.UserId), message, "NewAssignment");
        await _hub.Clients.Group(NotificationHub.TeamGroup(teamId)).SendAsync("assignmentChanged", new { incidentId, teamId });

        foreach (var member in team.Members)
            await EmailAsync(member.User, $"ResQ – new assignment ({i.ReferenceNumber})",
                $"<p>Your team <b>{E(team.TeamName)}</b> was assigned incident <b>{E(i.Title)}</b> ({i.ReferenceNumber}).</p><p>Address: {E(i.Address ?? "see the map")}</p>");
    });

    public Task AnalysisFinishedAsync(int incidentId) => Safe(() =>
        _hub.Clients.Group(NotificationHub.AdminsGroup).SendAsync("incidentChanged", new { incidentId, analysis = true }));

    // A late incident: alert the admins and the assigned team (bell + live + email).
    public Task EscalatedAsync(int incidentId, int level, string message) => Safe(async () =>
    {
        var i = await LoadAsync(incidentId);
        if (i is null) return;
        var admins = (await _users.GetUsersInRoleAsync(Roles.Admin)).ToList();
        var team = await _db.IncidentAssignments.AsNoTracking()
            .Where(a => a.IncidentId == incidentId && a.AssignmentStatus != ResQ.Domain.Enums.AssignmentStatus.Completed)
            .SelectMany(a => a.Team!.Members.Select(m => m.User!)).ToListAsync();

        await NotifyAsync(admins.Select(a => a.Id).Concat(team.Select(t => t.Id)), message, level == 1 ? "Escalation" : "Escalation2");
        await _hub.Clients.Group(NotificationHub.AdminsGroup).SendAsync("incidentChanged", new { incidentId, escalation = level });
        foreach (var u in admins.Concat(team).DistinctBy(u => u.Id))
            await EmailAsync(u, $"ResQ – {(level == 1 ? "late incident" : "STILL LATE")} ({i.ReferenceNumber})",
                $"<p>{E(message)}</p><p><b>{E(i.Title)}</b> – {E(i.Address ?? "")}</p>");
    });

    // "Me too": tell the reporter that others see the same problem. If the priority went up, tell the admins too.
    public Task CommunityConfirmedAsync(int incidentId, int confirmCount, string? raisedTo) => Safe(async () =>
    {
        var i = await LoadAsync(incidentId);
        if (i is null) return;
        await NotifyAsync(new[] { i.ReportedByUserId }, $"{confirmCount} people confirmed your report {i.ReferenceNumber}.", "Community");
        if (raisedTo is not null)
        {
            var admins = await _users.GetUsersInRoleAsync(Roles.Admin);
            await NotifyAsync(admins.Select(a => a.Id), $"Community raised {i.ReferenceNumber} to {raisedTo}: {confirmCount} people confirmed it.", "Community");
            await _hub.Clients.Group(NotificationHub.AdminsGroup).SendAsync("incidentChanged", new { incidentId });
        }
    });

    // The team moved: tell the citizens and admins who follow its active incidents (live map).
    public Task TeamLocationChangedAsync(int teamId) => Safe(async () =>
    {
        var team = await _db.ResponseTeams.AsNoTracking().FirstOrDefaultAsync(t => t.TeamId == teamId);
        if (team?.CurrentLatitude is null) return;
        var active = await _db.IncidentAssignments.AsNoTracking()
            .Where(a => a.TeamId == teamId && a.AssignmentStatus != ResQ.Domain.Enums.AssignmentStatus.Completed)
            .Select(a => new { a.IncidentId, a.Incident!.ReportedByUserId }).ToListAsync();
        foreach (var a in active)
        {
            var update = new { incidentId = a.IncidentId, teamId, latitude = team.CurrentLatitude, longitude = team.CurrentLongitude, at = team.LocationUpdatedAt };
            await _hub.Clients.Group(NotificationHub.UserGroup(a.ReportedByUserId)).SendAsync("teamLocation", update);
            await _hub.Clients.Group(NotificationHub.AdminsGroup).SendAsync("teamLocation", update);
        }
    });

    public Task UserRegisteredAsync(string userId) => Safe(async () =>
    {
        var user = await _users.FindByIdAsync(userId);
        await EmailAsync(user, "Welcome to ResQ",
            $"<p>Hello {E(user?.FullName ?? "")}, your ResQ account is ready.</p><p>You can now report incidents in your community.</p>");
    });

    // ---------------- my notifications ----------------

    public async Task<NotificationListResponse> GetMyAsync(string userId)
    {
        var mine = _db.Notifications.AsNoTracking().Where(n => n.UserId == userId);
        var unread = await mine.CountAsync(n => !n.IsRead);
        var items = await mine.OrderByDescending(n => n.CreatedAt).Take(50)
            .Select(n => new NotificationResponse(n.NotificationId, n.Message, n.NotificationType, n.IsRead, n.CreatedAt)).ToListAsync();
        return new NotificationListResponse(unread, items);
    }

    public async Task<bool> MarkReadAsync(int id, string userId)
    {
        var n = await _db.Notifications.FirstOrDefaultAsync(x => x.NotificationId == id && x.UserId == userId);
        if (n is null) return false;
        n.IsRead = true;
        await _db.SaveChangesAsync();
        return true;
    }

    public Task<int> MarkAllReadAsync(string userId) =>
        _db.Notifications.Where(n => n.UserId == userId && !n.IsRead).ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true));

    // ---------------- helpers ----------------

    private Task<Incident?> LoadAsync(int id) =>
        _db.Incidents.Include(i => i.ReportedByUser).FirstOrDefaultAsync(i => i.IncidentId == id);

    private async Task NotifyAsync(IEnumerable<string> userIds, string message, string type)
    {
        var ids = userIds.Distinct().ToList();
        if (message.Length > 500) message = message[..500];
        foreach (var id in ids)
            _db.Notifications.Add(new Notification { UserId = id, Message = message, NotificationType = type });
        await _db.SaveChangesAsync();

        foreach (var id in ids)
            await _hub.Clients.Group(NotificationHub.UserGroup(id)).SendAsync("notification", new { message, type, createdAt = DateTime.UtcNow });
    }

    private async Task EmailAsync(ApplicationUser? user, string subject, string body)
    {
        if (user?.Email is null) return;
        await _email.SendAsync(user.Email, user.FullName, subject, body);
    }

    private static string E(string s) => WebUtility.HtmlEncode(s);

    private async Task Safe(Func<Task> work)
    {
        try { await work(); }
        catch (Exception ex) { _logger.LogError(ex, "Notification / email step failed (the user's action was still saved)."); }
    }
}
