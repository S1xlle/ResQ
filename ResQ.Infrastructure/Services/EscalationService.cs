using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ResQ.Application.Interfaces;
using ResQ.Domain.Entities;
using ResQ.Infrastructure.Data;

namespace ResQ.Infrastructure.Services;

// Automatic escalation: if no team started work before the response time, alert the admins and the team.
// Level 1 = the time passed. Level 2 = still late after double the time (stronger alert). Each level is sent once.
public class EscalationService : IEscalationService
{
    private const int Rejected = 4, Assigned = 5;
    private readonly ResQDbContext _db;
    private readonly IIncidentEvents _events;
    private readonly IAuditService _audit;

    public EscalationService(ResQDbContext db, IIncidentEvents events, IAuditService audit)
    {
        _db = db;
        _events = events;
        _audit = audit;
    }

    public async Task<int> CheckAsync()
    {
        var now = DateTime.UtcNow;
        // Waiting for a response: New, UnderReview, Approved or Assigned, with a priority, and nobody started yet.
        var late = await _db.Incidents.Include(i => i.Priority).Include(i => i.Status)
            .Where(i => i.Priority != null && i.RespondedAt == null && i.StatusId <= Assigned && i.StatusId != Rejected
                     && i.EscalationLevel < 2 && i.CreatedAt.AddMinutes(i.Priority.ResponseMinutes) < now)
            .ToListAsync();

        // The history line is written in the name of the system (the first admin account).
        var systemUserId = await (from ur in _db.UserRoles join r in _db.Roles on ur.RoleId equals r.Id
                                  where r.Name == Roles.Admin select ur.UserId).FirstOrDefaultAsync();
        var sent = 0;
        foreach (var i in late)
        {
            var minutes = i.Priority!.ResponseMinutes;
            var level = i.CreatedAt.AddMinutes(minutes * 2) < now ? 2 : 1;
            if (level <= i.EscalationLevel) continue;

            i.EscalationLevel = level;
            var lateBy = (int)Math.Ceiling((now - i.CreatedAt.AddMinutes(minutes)).TotalMinutes);
            var text = level == 1
                ? $"Response time passed: {i.ReferenceNumber} ({i.Priority.PriorityName}) is {lateBy} min late."
                : $"STILL LATE: {i.ReferenceNumber} ({i.Priority.PriorityName}) is {lateBy} min late. Act now.";
            _db.IncidentUpdates.Add(new IncidentUpdate
            {
                IncidentId = i.IncidentId,
                UpdatedByUserId = systemUserId ?? i.ReportedByUserId,
                Status = i.Status!.StatusName,
                Description = (level == 1 ? "Automatic alert: " : "Second automatic alert: ") + $"the response time ({minutes} min) passed. Admins and the team were notified."
            });
            await _db.SaveChangesAsync();
            await _events.EscalatedAsync(i.IncidentId, level, text);
            await _audit.LogAsync(null, $"Escalation level {level}", "Incident", i.IncidentId.ToString());
            sent++;
        }
        return sent;
    }
}

// Runs the check every minute.
public class EscalationWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<EscalationWorker> _logger;

    public EscalationWorker(IServiceScopeFactory scopes, ILogger<EscalationWorker> logger)
    {
        _scopes = scopes;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        do
        {
            try
            {
                using var scope = _scopes.CreateScope();
                var sent = await scope.ServiceProvider.GetRequiredService<IEscalationService>().CheckAsync();
                if (sent > 0) _logger.LogInformation("Escalation: {Count} alert(s) sent.", sent);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Escalation check failed.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
