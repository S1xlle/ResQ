using System.ComponentModel.DataAnnotations;

namespace ResQ.Application.DTOs.Assignments;

// POST /api/assignments – give an approved incident to an available team.
public record CreateAssignmentRequest([Range(1, int.MaxValue)] int IncidentId, [Range(1, int.MaxValue)] int TeamId);

// Progress note / completion note from the team.
public record AssignmentNoteRequest([Required, MinLength(3), MaxLength(500)] string Note);

public record AssignmentResponse(
    int Id, int IncidentId, string ReferenceNumber, string IncidentTitle, string IncidentStatus,
    string? Priority, string CategoryName, decimal Latitude, decimal Longitude, string? Address,
    int TeamId, string TeamName, string Status, string AssignedBy, DateTime AssignedAt);

// Admin decisions on an incident.
public record ReviewNoteRequest([MaxLength(500)] string? Note);
public record RejectRequest([Required, MinLength(3), MaxLength(500)] string Reason);
public record ChangePriorityRequest([Range(1, 4)] int PriorityId);
public record ChangeCategoryRequest([Range(1, int.MaxValue)] int CategoryId);
