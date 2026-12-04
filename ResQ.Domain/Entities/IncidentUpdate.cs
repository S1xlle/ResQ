namespace ResQ.Domain.Entities;

// IncidentUpdates table – history of progress notes and status changes.
public class IncidentUpdate
{
    // PK.
    public int UpdateId { get; set; }

    // FK -> Incidents.
    public int IncidentId { get; set; }
    public Incident? Incident { get; set; }

    // FK -> Users (who wrote the update).
    public string UpdatedByUserId { get; set; } = "";
    public ApplicationUser? UpdatedByUser { get; set; }

    // The note, e.g. "Team arrived and started repairs".
    public string Description { get; set; } = "";

    // Status at that moment, e.g. "InProgress".
    public string Status { get; set; } = "";

    // When it happened.
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
