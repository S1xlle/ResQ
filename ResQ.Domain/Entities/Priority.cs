namespace ResQ.Domain.Entities;

// Priorities table – Low, Medium, High, Critical.
public class Priority
{
    // PK.
    public int PriorityId { get; set; }

    // Name, e.g. "High".
    public string PriorityName { get; set; } = "";

    // Order: 1 = Low ... 4 = Critical.
    public int PriorityLevel { get; set; }

    // Response time target (SLA): the team must start work within this many minutes.
    public int ResponseMinutes { get; set; }

    // Navigation: incidents with this priority.
    public ICollection<Incident> Incidents { get; set; } = new List<Incident>();
}
