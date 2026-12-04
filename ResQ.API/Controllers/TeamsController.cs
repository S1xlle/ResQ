using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ResQ.Application.DTOs.Teams;
using ResQ.Application.Interfaces;
using ResQ.Domain.Entities;
using ResQ.Infrastructure.Data;

namespace ResQ.API.Controllers;

// Response teams (fire team, road team...). Admin manages them; teams can read.
[ApiController]
[Route("api/teams")]
[Authorize(Roles = Roles.Admin)]
public class TeamsController : ControllerBase
{
    private readonly ResQDbContext _db;
    private readonly UserManager<ApplicationUser> _users;
    private readonly IAuditService _audit;
    private readonly IDispatchService _dispatch;
    private readonly IIncidentEvents _events;

    public TeamsController(ResQDbContext db, UserManager<ApplicationUser> users, IAuditService audit, IDispatchService dispatch, IIncidentEvents events)
    {
        _db = db;
        _users = users;
        _audit = audit;
        _dispatch = dispatch;
        _events = events;
    }

    private string UserId => User.FindFirst("sub")!.Value;

    private IQueryable<ResponseTeam> Teams => _db.ResponseTeams.Include(t => t.Members).ThenInclude(m => m.User);

    // GET /api/teams?available=true – all teams (or only the available ones).
    [HttpGet]
    [Authorize(Roles = Roles.Admin + "," + Roles.ResponseTeam)]
    public async Task<IActionResult> GetAll([FromQuery] bool? available)
    {
        var query = Teams.AsNoTracking();
        if (available is not null) query = query.Where(t => t.IsAvailable == available);
        var teams = await query.OrderBy(t => t.TeamName).ToListAsync();
        return Ok(teams.Select(ToResponse));
    }

    // GET /api/teams/{id}
    [HttpGet("{id:int}")]
    [Authorize(Roles = Roles.Admin + "," + Roles.ResponseTeam)]
    public async Task<IActionResult> GetById(int id)
    {
        var team = await Teams.AsNoTracking().FirstOrDefaultAsync(t => t.TeamId == id);
        return team is null ? NotFound(new { message = "Team not found." }) : Ok(ToResponse(team));
    }

    // POST /api/teams – create a team.
    [HttpPost]
    public async Task<IActionResult> Create(TeamRequest request)
    {
        if (await _db.ResponseTeams.AnyAsync(t => t.TeamName == request.TeamName))
            return Conflict(new { message = "A team with this name already exists." });

        var team = new ResponseTeam { TeamName = request.TeamName, Department = request.Department, Description = request.Description, BaseLatitude = request.BaseLatitude, BaseLongitude = request.BaseLongitude };
        _db.ResponseTeams.Add(team);
        await _db.SaveChangesAsync();
        await _audit.LogAsync(UserId, "Created team", "ResponseTeam", team.TeamId.ToString());
        return CreatedAtAction(nameof(GetById), new { id = team.TeamId }, ToResponse(team));
    }

    // PUT /api/teams/{id} – edit name, department, description.
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, TeamRequest request)
    {
        var team = await Teams.FirstOrDefaultAsync(t => t.TeamId == id);
        if (team is null) return NotFound(new { message = "Team not found." });
        if (await _db.ResponseTeams.AnyAsync(t => t.TeamName == request.TeamName && t.TeamId != id))
            return Conflict(new { message = "A team with this name already exists." });

        team.TeamName = request.TeamName;
        team.Department = request.Department;
        team.Description = request.Description;
        if (request.BaseLatitude is not null && request.BaseLongitude is not null) { team.BaseLatitude = request.BaseLatitude; team.BaseLongitude = request.BaseLongitude; }
        await _db.SaveChangesAsync();
        await _audit.LogAsync(UserId, "Updated team", "ResponseTeam", id.ToString());
        return Ok(ToResponse(team));
    }

    // POST /api/teams/{id}/members – add a user (must have the ResponseTeam role).
    [HttpPost("{id:int}/members")]
    public async Task<IActionResult> AddMember(int id, AddMemberRequest request)
    {
        var team = await _db.ResponseTeams.FindAsync(id);
        if (team is null) return NotFound(new { message = "Team not found." });

        var user = await _users.FindByIdAsync(request.UserId);
        if (user is null) return NotFound(new { message = "User not found." });
        if (!await _users.IsInRoleAsync(user, Roles.ResponseTeam))
            return BadRequest(new { message = "Only users with the ResponseTeam role can join a team." });
        if (await _db.TeamMembers.AnyAsync(m => m.TeamId == id && m.UserId == user.Id))
            return Conflict(new { message = "This user is already in the team." });

        _db.TeamMembers.Add(new TeamMember { TeamId = id, UserId = user.Id });
        await _db.SaveChangesAsync();
        await _audit.LogAsync(UserId, "Added team member " + user.Email, "ResponseTeam", id.ToString());
        return Ok(ToResponse((await Teams.AsNoTracking().FirstAsync(t => t.TeamId == id))));
    }

    // DELETE /api/teams/{id}/members/{userId} – remove a member.
    [HttpDelete("{id:int}/members/{userId}")]
    public async Task<IActionResult> RemoveMember(int id, string userId)
    {
        var member = await _db.TeamMembers.FirstOrDefaultAsync(m => m.TeamId == id && m.UserId == userId);
        if (member is null) return NotFound(new { message = "This user is not in the team." });

        _db.TeamMembers.Remove(member);
        await _db.SaveChangesAsync();
        await _audit.LogAsync(UserId, "Removed team member", "ResponseTeam", id.ToString());
        return NoContent();
    }

    // PATCH /api/teams/{id}/availability – available (true) or busy (false).
    [HttpPatch("{id:int}/availability")]
    public async Task<IActionResult> Availability(int id, TeamAvailabilityRequest request)
    {
        var team = await Teams.FirstOrDefaultAsync(t => t.TeamId == id);
        if (team is null) return NotFound(new { message = "Team not found." });

        team.IsAvailable = request.IsAvailable;
        await _db.SaveChangesAsync();
        await _audit.LogAsync(UserId, request.IsAvailable ? "Team available" : "Team busy", "ResponseTeam", id.ToString());
        return Ok(ToResponse(team));
    }

    // GET /api/teams/nearest?incidentId=5 – like Uber: available teams sorted by distance, with the time to arrive.
    [HttpGet("nearest")]
    public async Task<IActionResult> Nearest([FromQuery] int incidentId)
    {
        var r = await _dispatch.GetNearestTeamsAsync(incidentId);
        return r.Status == ResQ.Application.Common.ResultStatus.Ok ? Ok(r.Data) : NotFound(new { message = r.Message });
    }

    private static TeamResponse ToResponse(ResponseTeam t) => new(
        t.TeamId, t.TeamName, t.Department, t.Description, t.IsAvailable,
        t.Members.Select(m => new TeamMemberResponse(m.UserId, m.User?.FullName ?? "", m.User?.Email ?? "")).ToList(),
        t.BaseLatitude, t.BaseLongitude, t.CurrentLatitude, t.CurrentLongitude, t.LocationUpdatedAt);
}
