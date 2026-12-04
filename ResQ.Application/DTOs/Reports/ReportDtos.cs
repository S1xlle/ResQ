namespace ResQ.Application.DTOs.Reports;

// GET /api/reports/dashboard – all the admin's numbers in one answer.
public record DashboardResponse(
    int TotalIncidents,
    int New,                  // status New
    int Pending,              // Approved or Assigned – waiting for / given to a team
    int UnderInvestigation,   // UnderReview or InProgress – being worked on
    int Resolved,             // Resolved or Closed
    int HighPriority,         // priority High or Critical
    int TeamCount,
    IList<RecentIncident> RecentIncidents,
    int Overdue = 0);         // response time passed and no team started yet

// One line in "recent incidents" (the last 5).
public record RecentIncident(int Id, string ReferenceNumber, string Title, string CategoryName, string StatusName, DateTime CreatedAt,
    string? PriorityName = null, string? Address = null, int CategoryId = 0);

// GET /api/reports/monthly?year=2026 – one line per month (1..12).
public record MonthlyReportItem(int Month, string MonthName, int Total, int Resolved);

// GET /api/reports/categories – how many incidents in each category.
public record CategoryReportItem(int CategoryId, string CategoryName, int Total, int Resolved);

// GET /api/reports/teams – the work of each response team.
public record TeamReportItem(int TeamId, string TeamName, string Department, bool IsAvailable, int Members, int Assigned, int Completed);

// GET /api/reports/analytics – everything the charts need.
public record ChartItem(string Label, int Value);
public record TeamWorkloadItem(string TeamName, bool IsAvailable, int Active, int Completed);
public record AnalyticsResponse(
    IList<ChartItem> ByCategory,
    IList<ChartItem> ByPriority,
    IList<ChartItem> ByStatus,
    int ResolvedCount,
    int UnresolvedCount,
    IList<ChartItem> ByLocation,
    IList<ChartItem> Daily,
    IList<ChartItem> Weekly,
    IList<ChartItem> Monthly,
    IList<TeamWorkloadItem> Teams,
    double? AverageResolutionHours);
