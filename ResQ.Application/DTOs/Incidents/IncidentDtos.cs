using System.ComponentModel.DataAnnotations;

namespace ResQ.Application.DTOs.Incidents;

// DTO = the "form" (the paper the citizen fills in, or the paper they get back).

// POST /api/incidents – the citizen reports a new incident.
public record CreateIncidentRequest(
    [Required, MinLength(3), MaxLength(150)] string Title,
    [Required, MinLength(5), MaxLength(2000)] string Description,
    [Range(1, int.MaxValue)] int CategoryId,
    [Range(-90, 90)] decimal Latitude,
    [Range(-180, 180)] decimal Longitude,
    [MaxLength(300)] string? Address);

// PUT /api/incidents/{id} – the citizen edits their incident (only while it is New).
public record UpdateIncidentRequest(
    [Required, MinLength(3), MaxLength(150)] string Title,
    [Required, MinLength(5), MaxLength(2000)] string Description,
    [Range(1, int.MaxValue)] int CategoryId,
    [Range(-90, 90)] decimal Latitude,
    [Range(-180, 180)] decimal Longitude,
    [MaxLength(300)] string? Address);

// PATCH /api/incidents/{id}/status – the admin changes the status (e.g. 2 = UnderReview).
public record UpdateIncidentStatusRequest(
    [Range(1, int.MaxValue)] int StatusId,
    [MaxLength(500)] string? Note);

// What comes back.
public record IncidentResponse(
    int Id,
    string ReferenceNumber,
    string Title,
    string Description,
    int CategoryId,
    string CategoryName,
    string? PriorityName,
    int StatusId,
    string StatusName,
    decimal Latitude,
    decimal Longitude,
    string? Address,
    string ReportedBy,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    DateTime? DueAt = null,          // the team must start work before this time (SLA)
    DateTime? RespondedAt = null,    // when the team started work
    int EscalationLevel = 0,         // 1 = late, 2 = still late
    int ConfirmCount = 0);           // "Me too" from other citizens

// One line in the incident's history (IncidentUpdates table).
public record IncidentHistoryItem(string Status, string Description, string UpdatedBy, DateTime CreatedAt);

// One photo of an incident. Url = where the browser can open it.
public record IncidentImageResponse(int Id, string Url, DateTime UploadedAt);

// GET /api/incidents?search=fire&categoryId=3&statusId=1&from=2026-11-01&to=2026-11-30&page=1&pageSize=10
// Every filter is optional (empty = no filter).
public class IncidentQuery
{
    [MaxLength(100)] public string? Search { get; set; }       // a word in the title, description, address or reference number
    public int? CategoryId { get; set; }
    public int? PriorityId { get; set; }
    public int? StatusId { get; set; }
    public List<int> StatusIds { get; set; } = new();     // more than one status, e.g. ?statusIds=7&statusIds=8 (Resolved + Closed)
    public List<int> PriorityIds { get; set; } = new();
    public bool? Overdue { get; set; }                     // true = the response time has passed and no team started yet   // e.g. ?priorityIds=3&priorityIds=4 (High + Critical)
    public DateTime? From { get; set; }                          // created on or after this date
    public DateTime? To { get; set; }                            // created on or before this date
    [Range(1, int.MaxValue)] public int Page { get; set; } = 1;
    [Range(1, 50)] public int PageSize { get; set; } = 10;
}
