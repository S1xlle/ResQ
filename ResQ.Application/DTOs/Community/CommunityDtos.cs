namespace ResQ.Application.DTOs.Community;

// ---------- 1. Live city pulse (public, no login) ----------
// Only safe data: no names, no titles, and the location is rounded (about 100 m) for privacy.
public record PulsePoint(int CategoryId, string Category, string Status, decimal Latitude, decimal Longitude, DateTime CreatedAt);
public record PulseResponse(int ReportedToday, int ReportedThisWeek, int SolvedThisWeek, int TeamsOnDuty,
    int? AverageResponseMinutes, IList<PulsePoint> Recent);

// ---------- 2. "Me too" ----------
// Open problems near a place, so a citizen can confirm one instead of sending the same report again.
public record NearbyIncident(int Id, string ReferenceNumber, string Title, int CategoryId, string Category, string Status,
    int DistanceMeters, int ConfirmCount, bool ConfirmedByMe, bool IsMine, DateTime CreatedAt);
public record ConfirmResult(int IncidentId, int ConfirmCount, string? PriorityName, bool PriorityRaised);

// ---------- 5. Risk forecast ----------
// The city is cut into squares (about 500 m). Each square gets a risk score from its past reports:
// more reports, more serious, more recent = higher risk. If problems repeat, we estimate when the next one comes.
public record RiskSpot(decimal Latitude, decimal Longitude, int Score, string Level, int Reports, int ReportsLast30Days,
    string TopCategory, int? RepeatEveryDays, DateTime? NextExpected, string? Place);
public record CategoryTrend(string Category, int Last30Days, int Previous30Days, int ChangePercent);
public record RiskForecast(DateTime GeneratedAt, int IncidentsAnalysed, IList<RiskSpot> Spots, IList<CategoryTrend> Trends);
