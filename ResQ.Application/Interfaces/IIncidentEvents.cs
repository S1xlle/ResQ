namespace ResQ.Application.Interfaces;

// Things that happen to an incident. Each one sends notifications (SignalR) and emails.
// They never throw – a failed email must not block the user.
public interface IIncidentEvents
{
    Task IncidentSubmittedAsync(int incidentId);
    Task StatusChangedAsync(int incidentId, string newStatus);
    Task TeamAssignedAsync(int incidentId, int teamId);
    Task AnalysisFinishedAsync(int incidentId);
    Task UserRegisteredAsync(string userId);
    Task TeamLocationChangedAsync(int teamId);
    Task EscalatedAsync(int incidentId, int level, string message);
    Task CommunityConfirmedAsync(int incidentId, int confirmCount, string? raisedTo);
}
