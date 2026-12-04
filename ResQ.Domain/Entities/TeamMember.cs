namespace ResQ.Domain.Entities;

// TeamMembers table – junction table: Users <-> ResponseTeams (many-to-many).
public class TeamMember
{
    // PK.
    public int TeamMemberId { get; set; }

    // FK -> ResponseTeams.
    public int TeamId { get; set; }
    public ResponseTeam? Team { get; set; }

    // FK -> Users.
    public string UserId { get; set; } = "";
    public ApplicationUser? User { get; set; }
}
