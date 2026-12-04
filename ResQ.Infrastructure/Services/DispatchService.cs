using Microsoft.EntityFrameworkCore;
using ResQ.Application.Common;
using ResQ.Application.DTOs.Teams;
using ResQ.Application.Interfaces;
using ResQ.Domain.Entities;
using ResQ.Domain.Enums;
using ResQ.Infrastructure.Data;

namespace ResQ.Infrastructure.Services;

// Finds the closest team (like Uber) and tracks the team on its way (like a delivery app).
public class DispatchService : IDispatchService
{
    // A live location older than this is not trusted; the station is used instead.
    private static readonly TimeSpan LiveFor = TimeSpan.FromMinutes(10);

    private readonly ResQDbContext _db;
    public DispatchService(ResQDbContext db) => _db = db;

    // Live GPS if it is recent, otherwise the team's station.
    private static (decimal Lat, decimal Lng, bool Live)? Position(ResponseTeam t)
    {
        if (t.CurrentLatitude is not null && t.CurrentLongitude is not null && t.LocationUpdatedAt > DateTime.UtcNow - LiveFor)
            return (t.CurrentLatitude.Value, t.CurrentLongitude.Value, true);
        if (t.BaseLatitude is not null && t.BaseLongitude is not null)
            return (t.BaseLatitude.Value, t.BaseLongitude.Value, false);
        return null;
    }

    public async Task<ServiceResult<IList<NearestTeamResponse>>> GetNearestTeamsAsync(int incidentId)
    {
        var incident = await _db.Incidents.AsNoTracking().Include(i => i.Category).FirstOrDefaultAsync(i => i.IncidentId == incidentId);
        if (incident is null) return ServiceResult<IList<NearestTeamResponse>>.NotFound("Incident not found.");
        // The department that handles this type (fire -> Civil Defense). The right department beats a closer wrong one.
        var department = ResQ.Infrastructure.Ai.KeywordFallback.DepartmentFor(incident.Category?.CategoryName ?? "");

        var teams = await _db.ResponseTeams.AsNoTracking().Include(t => t.Members).ToListAsync();
        var list = teams.Select(t =>
        {
            var p = Position(t);
            double? meters = p is null ? null : GeoMath.DistanceMeters((double)incident.Latitude, (double)incident.Longitude, (double)p.Value.Lat, (double)p.Value.Lng);
            return new { t, p, meters };
        })
        // Available teams with members first, then the closest; teams without a location last.
        .OrderByDescending(x => x.t.IsAvailable && x.t.Members.Count > 0)
        .ThenBy(x => x.meters ?? double.MaxValue)
        .ToList();

        var ready = list.Where(x => x.t.IsAvailable && x.t.Members.Count > 0 && x.meters is not null).ToList();
        var best = ready.FirstOrDefault(x => x.t.Department == department) ?? ready.FirstOrDefault();
        // The best match goes on top; the others stay closest first.
        if (best is not null) { list.Remove(best); list.Insert(0, best); }
        IList<NearestTeamResponse> result = list.Select(x => new NearestTeamResponse(
            x.t.TeamId, x.t.TeamName, x.t.Department, x.t.Members.Count, x.t.IsAvailable,
            x.meters is null ? null : Math.Round(x.meters.Value / 1000, 1),
            x.meters is null ? null : GeoMath.EtaMinutes(x.meters.Value),
            x.p?.Live ?? false, x.t.LocationUpdatedAt, ReferenceEquals(x, best), x.t.Department == department)).ToList();
        return ServiceResult<IList<NearestTeamResponse>>.Ok(result);
    }

    public async Task<ServiceResult<IList<int>>> UpdateMyLocationAsync(string userId, decimal latitude, decimal longitude)
    {
        var teams = await _db.ResponseTeams.Where(t => t.Members.Any(m => m.UserId == userId)).ToListAsync();
        if (teams.Count == 0) return ServiceResult<IList<int>>.Forbidden("You are not a member of any team.");

        foreach (var t in teams)
        {
            t.CurrentLatitude = Math.Round(latitude, 6);
            t.CurrentLongitude = Math.Round(longitude, 6);
            t.LocationUpdatedAt = DateTime.UtcNow;
        }
        await _db.SaveChangesAsync();
        return ServiceResult<IList<int>>.Ok(teams.Select(t => t.TeamId).ToList());
    }

    public async Task<ServiceResult<TrackingResponse>> GetTrackingAsync(int incidentId, string userId, bool isStaff)
    {
        var incident = await _db.Incidents.AsNoTracking().Include(i => i.Status).Include(i => i.Priority)
            .FirstOrDefaultAsync(i => i.IncidentId == incidentId);
        if (incident is null) return ServiceResult<TrackingResponse>.NotFound("Incident not found.");
        if (!isStaff && incident.ReportedByUserId != userId)
            return ServiceResult<TrackingResponse>.Forbidden("You can only track your own incidents.");

        var due = incident.Priority is null ? (DateTime?)null : incident.CreatedAt.AddMinutes(incident.Priority.ResponseMinutes);
        var assignment = await _db.IncidentAssignments.AsNoTracking().Include(a => a.Team)
            .Where(a => a.IncidentId == incidentId).OrderByDescending(a => a.AssignedAt).FirstOrDefaultAsync();

        var status = incident.Status!.StatusName;
        var p = assignment?.Team is null ? null : Position(assignment.Team);
        // Show the team on the map only while it is on its way or working.
        var moving = assignment is not null && assignment.AssignmentStatus != AssignmentStatus.Completed && p is not null;
        double? meters = moving ? GeoMath.DistanceMeters((double)incident.Latitude, (double)incident.Longitude, (double)p!.Value.Lat, (double)p.Value.Lng) : null;

        return ServiceResult<TrackingResponse>.Ok(new TrackingResponse(
            incidentId, status, incident.Latitude, incident.Longitude,
            assignment?.Team?.TeamName,
            moving ? p!.Value.Lat : null, moving ? p!.Value.Lng : null, moving && p!.Value.Live, moving ? assignment!.Team!.LocationUpdatedAt : null,
            meters is null ? null : Math.Round(meters.Value / 1000, 2),
            meters is null ? null : (meters < 80 ? 0 : GeoMath.EtaMinutes(meters.Value)),
            due, incident.RespondedAt));
    }
}
