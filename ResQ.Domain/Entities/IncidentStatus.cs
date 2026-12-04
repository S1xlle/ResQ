namespace ResQ.Domain.Entities;

// IncidentStatuses table – New, UnderReview, Approved, Rejected, Assigned,
// InProgress, Resolved, Closed, Cancelled.
public class IncidentStatus
{
    // PK.
    public int StatusId { get; set; }

    // Name, e.g. "InProgress".
    public string StatusName { get; set; } = "";

    // Navigation: incidents that currently have this status.
    public ICollection<Incident> Incidents { get; set; } = new List<Incident>();
}
