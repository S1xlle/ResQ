namespace ResQ.Domain.Entities;

// AuditLogs table – who did what and when (for the admin).
public class AuditLog
{
    // PK.
    public int AuditId { get; set; }

    // FK -> Users (who did the action). Null for system actions.
    public string? UserId { get; set; }
    public ApplicationUser? User { get; set; }

    // e.g. "IncidentApproved".
    public string Action { get; set; } = "";

    // Table affected, e.g. "Incident".
    public string EntityName { get; set; } = "";

    // ID of the affected record.
    public string EntityId { get; set; } = "";

    // When it happened.
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
