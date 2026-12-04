namespace ResQ.Domain.Entities;

// ResponseTeams table – teams that fix incidents (Road Maintenance, Electrical, ...).
public class ResponseTeam
{
    // PK.
    public int TeamId { get; set; }

    // Team name.
    public string TeamName { get; set; } = "";

    // Department, e.g. "Drainage Department".
    public string Department { get; set; } = "";

    // Optional description.
    public string? Description { get; set; }

    // true = can receive new assignments.
    public bool IsAvailable { get; set; } = true;

    // Where the team is based (station). Used when there is no live location.
    public decimal? BaseLatitude { get; set; }
    public decimal? BaseLongitude { get; set; }

    // Live location from a team member's phone (GPS), like a delivery app.
    public decimal? CurrentLatitude { get; set; }
    public decimal? CurrentLongitude { get; set; }
    public DateTime? LocationUpdatedAt { get; set; }

    // Navigation: members (many-to-many with users through TeamMembers).
    public ICollection<TeamMember> Members { get; set; } = new List<TeamMember>();

    // Navigation: incidents assigned to this team.
    public ICollection<IncidentAssignment> Assignments { get; set; } = new List<IncidentAssignment>();
}
