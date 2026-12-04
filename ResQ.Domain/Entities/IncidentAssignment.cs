using ResQ.Domain.Enums;

namespace ResQ.Domain.Entities;

// IncidentAssignments table – which team was assigned to which incident.
public class IncidentAssignment
{
    // PK.
    public int AssignmentId { get; set; }

    // FK -> Incidents.
    public int IncidentId { get; set; }
    public Incident? Incident { get; set; }

    // FK -> ResponseTeams.
    public int TeamId { get; set; }
    public ResponseTeam? Team { get; set; }

    // FK -> Users (the admin who assigned it).
    public string AssignedByUserId { get; set; } = "";
    public ApplicationUser? AssignedByUser { get; set; }

    // When it was assigned.
    public DateTime AssignedAt { get; set; } = DateTime.UtcNow;

    // Assigned -> Acknowledged -> InProgress -> Completed.
    public AssignmentStatus AssignmentStatus { get; set; } = AssignmentStatus.Assigned;
}
