using System.ComponentModel.DataAnnotations;

namespace ResQ.Application.DTOs.Teams;

public record TeamMemberResponse(string UserId, string FullName, string Email);

public record TeamResponse(int Id, string TeamName, string Department, string? Description, bool IsAvailable, IList<TeamMemberResponse> Members,
    decimal? BaseLatitude = null, decimal? BaseLongitude = null, decimal? CurrentLatitude = null, decimal? CurrentLongitude = null, DateTime? LocationUpdatedAt = null);

// POST / PUT /api/teams
public record TeamRequest(
    [Required, MinLength(3), MaxLength(100)] string TeamName,
    [Required, MaxLength(100)] string Department,
    [MaxLength(300)] string? Description,
    [Range(-90, 90)] decimal? BaseLatitude = null,      // the team's station (optional)
    [Range(-180, 180)] decimal? BaseLongitude = null);

// POST /api/teams/{id}/members
public record AddMemberRequest([Required] string UserId);

// PATCH /api/teams/{id}/availability
public record TeamAvailabilityRequest(bool IsAvailable);

// POST /api/teams/my-location – the team member's phone sends its GPS position.
public record LocationRequest([Range(-90, 90)] decimal Latitude, [Range(-180, 180)] decimal Longitude);

// GET /api/teams/nearest?incidentId= – like Uber: the closest available teams first.
public record NearestTeamResponse(int TeamId, string TeamName, string Department, int Members, bool IsAvailable,
    double? DistanceKm, int? EtaMinutes, bool LiveLocation, DateTime? LocationUpdatedAt, bool Recommended, bool RightDepartment = false);

// GET /api/incidents/{id}/tracking – where the team is now, like a delivery app.
public record TrackingResponse(int IncidentId, string Status, decimal IncidentLatitude, decimal IncidentLongitude,
    string? TeamName, decimal? TeamLatitude, decimal? TeamLongitude, bool LiveLocation, DateTime? LocationUpdatedAt,
    double? DistanceKm, int? EtaMinutes, DateTime? DueAt, DateTime? RespondedAt);
