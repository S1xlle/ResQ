namespace ResQ.Domain.Entities;

// IncidentConfirmations table – "Me too": another citizen says "I see this problem too".
// One person can confirm the same incident only once. Many confirmations raise the priority.
public class IncidentConfirmation
{
    public int ConfirmationId { get; set; }

    public int IncidentId { get; set; }
    public Incident? Incident { get; set; }

    public string UserId { get; set; } = "";
    public ApplicationUser? User { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
