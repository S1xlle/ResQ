using Microsoft.EntityFrameworkCore;
using ResQ.Application.Common;
using ResQ.Application.DTOs.Community;
using ResQ.Application.Interfaces;
using ResQ.Domain.Entities;
using ResQ.Infrastructure.Data;

namespace ResQ.Infrastructure.Services;

// 1. Live city pulse  2. "Me too" confirmations  5. Risk forecast.
public class CommunityService : ICommunityService
{
    // Status ids (see the seed in ResQDbContext).
    private const int Rejected = 4, Resolved = 7, Closed = 8, Cancelled = 9;
    // "Me too" rule: 3 confirmations -> at least Medium, 5 -> at least High. Critical stays the admin's decision.
    public const int MediumAt = 3, HighAt = 5;

    private readonly ResQDbContext _db;
    private readonly IAuditService _audit;
    private readonly IIncidentEvents _events;

    public CommunityService(ResQDbContext db, IAuditService audit, IIncidentEvents events)
    {
        _db = db;
        _audit = audit;
        _events = events;
    }

    // ---------- 1. Live city pulse ----------
    public async Task<PulseResponse> GetPulseAsync()
    {
        var now = DateTime.UtcNow;
        var today = now.Date;
        var week = now.AddDays(-7);
        var visible = _db.Incidents.AsNoTracking().Where(i => i.StatusId != Rejected && i.StatusId != Cancelled);

        var reportedToday = await visible.CountAsync(i => i.CreatedAt >= today);
        var reportedWeek = await visible.CountAsync(i => i.CreatedAt >= week);
        var solvedWeek = await _db.Incidents.AsNoTracking().CountAsync(i => (i.StatusId == Resolved || i.StatusId == Closed) && (i.UpdatedAt ?? i.CreatedAt) >= week);
        var teamsOnDuty = await _db.ResponseTeams.AsNoTracking().CountAsync(t => t.IsAvailable);

        var responded = await _db.Incidents.AsNoTracking().Where(i => i.RespondedAt != null && i.CreatedAt >= now.AddDays(-30))
            .Select(i => new { i.CreatedAt, i.RespondedAt }).ToListAsync();
        int? avg = responded.Count == 0 ? null : (int)Math.Round(responded.Average(x => (x.RespondedAt!.Value - x.CreatedAt).TotalMinutes));

        // Rounded to 3 decimals (about 100 m): enough for the map, not enough to find someone's house.
        var recent = await visible.Where(i => i.CreatedAt >= now.AddDays(-30)).OrderByDescending(i => i.CreatedAt).Take(40)
            .Select(i => new { i.CategoryId, Category = i.Category!.CategoryName, Status = i.Status!.StatusName, i.Latitude, i.Longitude, i.CreatedAt })
            .ToListAsync();
        var points = recent.Select(x => new PulsePoint(x.CategoryId, x.Category, x.Status, Math.Round(x.Latitude, 3), Math.Round(x.Longitude, 3), x.CreatedAt)).ToList();

        return new PulseResponse(reportedToday, reportedWeek, solvedWeek, teamsOnDuty, avg, points);
    }

    // ---------- 2. "Me too" ----------
    public async Task<IList<NearbyIncident>> GetNearbyAsync(decimal latitude, decimal longitude, string userId)
    {
        var since = DateTime.UtcNow.AddDays(-14);
        // Rough box first (0.01° ≈ 1.1 km), then the exact distance.
        var list = await _db.Incidents.AsNoTracking()
            .Where(i => i.StatusId != Rejected && i.StatusId != Resolved && i.StatusId != Closed && i.StatusId != Cancelled
                     && i.CreatedAt >= since
                     && i.Latitude >= latitude - 0.01m && i.Latitude <= latitude + 0.01m
                     && i.Longitude >= longitude - 0.01m && i.Longitude <= longitude + 0.01m)
            .Select(i => new
            {
                i.IncidentId, i.ReferenceNumber, i.Title, i.CategoryId, Category = i.Category!.CategoryName, Status = i.Status!.StatusName,
                i.Latitude, i.Longitude, i.ConfirmCount, i.CreatedAt, Mine = i.ReportedByUserId == userId,
                Confirmed = i.Confirmations.Any(c => c.UserId == userId)
            }).ToListAsync();

        return list
            .Select(i => new NearbyIncident(i.IncidentId, i.ReferenceNumber, i.Title, i.CategoryId, i.Category, i.Status,
                (int)GeoMath.DistanceMeters((double)latitude, (double)longitude, (double)i.Latitude, (double)i.Longitude),
                i.ConfirmCount, i.Confirmed, i.Mine, i.CreatedAt))
            .Where(i => i.DistanceMeters <= 1000)
            .OrderBy(i => i.DistanceMeters).Take(5).ToList();
    }

    public async Task<ServiceResult<ConfirmResult>> ConfirmAsync(int incidentId, string userId)
    {
        var i = await _db.Incidents.Include(x => x.Priority).Include(x => x.Status).FirstOrDefaultAsync(x => x.IncidentId == incidentId);
        if (i is null) return ServiceResult<ConfirmResult>.NotFound("Incident not found.");
        if (i.ReportedByUserId == userId) return ServiceResult<ConfirmResult>.BadRequest("This is your own report.");
        if (i.StatusId is Rejected or Resolved or Closed or Cancelled) return ServiceResult<ConfirmResult>.BadRequest("This problem is already finished.");
        if (await _db.IncidentConfirmations.AnyAsync(c => c.IncidentId == incidentId && c.UserId == userId))
            return ServiceResult<ConfirmResult>.BadRequest("You already confirmed this problem.");

        _db.IncidentConfirmations.Add(new IncidentConfirmation { IncidentId = incidentId, UserId = userId });
        i.ConfirmCount++;

        // More people = more urgent. Never lowers the priority, never sets Critical.
        var wanted = i.ConfirmCount >= HighAt ? 3 : i.ConfirmCount >= MediumAt ? 2 : 0;
        string? raisedTo = null;
        if (wanted > 0 && (i.Priority is null || i.Priority.PriorityLevel < wanted))
        {
            var p = await _db.Priorities.FirstAsync(x => x.PriorityLevel == wanted);
            i.PriorityId = p.PriorityId;
            i.Priority = p;
            raisedTo = p.PriorityName;
            i.UpdatedAt = DateTime.UtcNow;
            _db.IncidentUpdates.Add(new IncidentUpdate
            {
                IncidentId = i.IncidentId, UpdatedByUserId = userId, Status = i.Status!.StatusName,
                Description = $"Community: {i.ConfirmCount} people confirmed this problem. Priority raised to {p.PriorityName}."
            });
        }

        try { await _db.SaveChangesAsync(); }
        catch (DbUpdateException) { return ServiceResult<ConfirmResult>.BadRequest("You already confirmed this problem."); } // pressed twice at the same moment

        await _audit.LogAsync(userId, "Confirmed incident (Me too)", "Incident", incidentId.ToString());
        if (raisedTo is not null) await _audit.LogAsync(null, $"Community raised priority to {raisedTo}", "Incident", incidentId.ToString());
        await _events.CommunityConfirmedAsync(incidentId, i.ConfirmCount, raisedTo);

        return ServiceResult<ConfirmResult>.Ok(new ConfirmResult(incidentId, i.ConfirmCount, i.Priority?.PriorityName, raisedTo is not null));
    }

    // ---------- 5. Risk forecast ----------
    // Score of one report = how serious (priority 1–4, unknown = 1) × how recent (half the weight every 45 days)
    // × (1 + confirmations / 5). A square's score = the sum, shown as 0–100 next to the riskiest square.
    public async Task<RiskForecast> GetRiskForecastAsync()
    {
        var now = DateTime.UtcNow;
        var data = await _db.Incidents.AsNoTracking()
            .Where(i => i.StatusId != Rejected && i.StatusId != Cancelled && i.CreatedAt >= now.AddDays(-365))
            .Select(i => new { i.Latitude, i.Longitude, i.CreatedAt, i.ConfirmCount, i.Address, Level = i.Priority != null ? i.Priority.PriorityLevel : 1, Category = i.Category!.CategoryName })
            .ToListAsync();

        const decimal cell = 0.005m; // ≈ 500 m
        var spots = data.GroupBy(i => (Lat: Math.Floor(i.Latitude / cell), Lng: Math.Floor(i.Longitude / cell)))
            .Select(g =>
            {
                var raw = g.Sum(i => i.Level * Math.Pow(0.5, (now - i.CreatedAt).TotalDays / 45) * (1 + i.ConfirmCount / 5.0));
                var dates = g.Select(i => i.CreatedAt).OrderBy(d => d).ToList();
                int? every = null; DateTime? next = null;
                if (dates.Count >= 2)
                {
                    var gap = (dates[^1] - dates[0]).TotalDays / (dates.Count - 1);
                    every = Math.Max(1, (int)Math.Round(gap));
                    next = dates[^1].AddDays(Math.Max(1, gap));
                    if (next < now) next = now.Date.AddDays(1); // overdue: it can happen any day now
                }
                var place = g.Where(i => !string.IsNullOrWhiteSpace(i.Address)).GroupBy(i => i.Address!.Split(',')[0].Trim())
                    .OrderByDescending(x => x.Count()).Select(x => x.Key).FirstOrDefault();
                return new
                {
                    Lat = Math.Round(g.Average(i => i.Latitude), 4), Lng = Math.Round(g.Average(i => i.Longitude), 4), Raw = raw,
                    Count = g.Count(), Last30 = g.Count(i => i.CreatedAt >= now.AddDays(-30)),
                    Top = g.GroupBy(i => i.Category).OrderByDescending(x => x.Count()).First().Key, Every = every, Next = next, Place = place
                };
            })
            .OrderByDescending(s => s.Raw).Take(15).ToList();

        var max = spots.Count == 0 ? 1 : spots.Max(s => s.Raw);
        var result = spots.Select(s =>
        {
            var score = (int)Math.Round(s.Raw / max * 100);
            var level = score >= 70 ? "High" : score >= 35 ? "Medium" : "Low";
            return new RiskSpot(s.Lat, s.Lng, score, level, s.Count, s.Last30, s.Top, s.Every, s.Next, s.Place);
        }).ToList();

        // Rising / falling problem types: last 30 days vs the 30 days before.
        var trends = data.GroupBy(i => i.Category).Select(g =>
        {
            var last = g.Count(i => i.CreatedAt >= now.AddDays(-30));
            var prev = g.Count(i => i.CreatedAt < now.AddDays(-30) && i.CreatedAt >= now.AddDays(-60));
            var change = prev == 0 ? (last > 0 ? 100 : 0) : (int)Math.Round((last - prev) * 100.0 / prev);
            return new CategoryTrend(g.Key, last, prev, change);
        }).Where(t => t.Last30Days + t.Previous30Days > 0).OrderByDescending(t => t.Last30Days).ToList();

        return new RiskForecast(now, data.Count, result, trends);
    }
}
