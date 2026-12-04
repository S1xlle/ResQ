namespace ResQ.Domain.Entities;

// Incidents table – the MAIN table. Every report sent by a citizen.
public class Incident
{
    // PK.
    public int IncidentId { get; set; }

    // Unique reference number shown to the citizen, e.g. "RQ-2026-000123".
    public string ReferenceNumber { get; set; } = "";

    // Short title, e.g. "Large pothole near the university".
    public string Title { get; set; } = "";

    // Full description written by the citizen.
    public string Description { get; set; } = "";

    // FK -> Categories (type of problem).
    public int CategoryId { get; set; }
    public Category? Category { get; set; }

    // FK -> Priorities (null until the admin decides).
    public int? PriorityId { get; set; }
    public Priority? Priority { get; set; }

    // FK -> IncidentStatuses (current status).
    public int StatusId { get; set; }
    public IncidentStatus? Status { get; set; }

    // FK -> Users (the citizen who reported it).
    public string ReportedByUserId { get; set; } = "";
    public ApplicationUser? ReportedByUser { get; set; }

    // Location on the map.
    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }

    // Optional readable address.
    public string? Address { get; set; }

    // Dates.
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    // When the team started working (first InProgress). Used to check the response time.
    public DateTime? RespondedAt { get; set; }

    // 0 = not escalated, 1 = response time passed (admins + team alerted), 2 = still late after double the time.
    public int EscalationLevel { get; set; }

    // How many other citizens pressed "Me too" (kept here so lists are fast).
    public int ConfirmCount { get; set; }

    // Navigation (one incident -> many ...).
    public ICollection<IncidentImage> Images { get; set; } = new List<IncidentImage>();
    public ICollection<IncidentUpdate> Updates { get; set; } = new List<IncidentUpdate>();
    public ICollection<IncidentAssignment> Assignments { get; set; } = new List<IncidentAssignment>();
    public ICollection<IncidentConfirmation> Confirmations { get; set; } = new List<IncidentConfirmation>();
    public ICollection<AIAnalysis> AIAnalyses { get; set; } = new List<AIAnalysis>();
}
