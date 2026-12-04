using Microsoft.EntityFrameworkCore;
using ResQ.Application.Common;
using ResQ.Application.DTOs.Reports;
using ResQ.Application.Interfaces;
using ResQ.Infrastructure.Data;

namespace ResQ.Infrastructure.Services;

// The "calculator": counts incidents with LINQ. The database does the counting (fast).
public class ReportService : IReportService
{
    // Status ids from the seed data (IncidentStatuses table).
    private const int New = 1, UnderReview = 2, Approved = 3, Assigned = 5, InProgress = 6, Resolved = 7, Closed = 8;
    private const int HighLevel = 3; // PriorityLevel 3 = High, 4 = Critical

    private readonly ResQDbContext _db;

    public ReportService(ResQDbContext db) => _db = db;

    public async Task<DashboardResponse> GetDashboardAsync()
    {
        var incidents = _db.Incidents.AsNoTracking();

        // Count how many incidents are in each status – one query.
        var byStatus = await incidents.GroupBy(i => i.StatusId)
            .Select(g => new { StatusId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.StatusId, x => x.Count);
        int Count(params int[] ids) => ids.Sum(id => byStatus.GetValueOrDefault(id));

        var highPriority = await incidents.CountAsync(i => i.Priority != null && i.Priority.PriorityLevel >= HighLevel);
        var teamCount = await _db.ResponseTeams.CountAsync();
        var now = DateTime.UtcNow;
        var overdue = await incidents.CountAsync(i => i.Priority != null && i.RespondedAt == null && i.StatusId <= Assigned && i.StatusId != 4
                                                   && i.CreatedAt.AddMinutes(i.Priority.ResponseMinutes) < now);

        var recent = await incidents.OrderByDescending(i => i.CreatedAt).Take(5)
            .Select(i => new RecentIncident(i.IncidentId, i.ReferenceNumber, i.Title, i.Category!.CategoryName, i.Status!.StatusName, i.CreatedAt,
                i.Priority != null ? i.Priority.PriorityName : null, i.Address, i.CategoryId))
            .ToListAsync();

        return new DashboardResponse(
            TotalIncidents: byStatus.Values.Sum(),
            New: Count(New),
            Pending: Count(Approved, Assigned),
            UnderInvestigation: Count(UnderReview, InProgress),
            Resolved: Count(Resolved, Closed),
            HighPriority: highPriority,
            TeamCount: teamCount,
            RecentIncidents: recent,
            Overdue: overdue);
    }

    // 12 lines (Jan..Dec): how many incidents were reported each month, and how many are solved.
    public async Task<IList<MonthlyReportItem>> GetMonthlyAsync(int year)
    {
        var counts = await _db.Incidents.AsNoTracking()
            .Where(i => i.CreatedAt.Year == year)
            .GroupBy(i => i.CreatedAt.Month)
            .Select(g => new { Month = g.Key, Total = g.Count(), Resolved = g.Count(i => i.StatusId == Resolved || i.StatusId == Closed) })
            .ToListAsync();

        return Enumerable.Range(1, 12).Select(m =>
        {
            var c = counts.FirstOrDefault(x => x.Month == m);
            return new MonthlyReportItem(m, System.Globalization.CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(m), c?.Total ?? 0, c?.Resolved ?? 0);
        }).ToList();
    }

    // Every category (even with 0 incidents), most reported first.
    public async Task<IList<CategoryReportItem>> GetByCategoryAsync()
    {
        var list = await _db.Categories.AsNoTracking()
            .Select(c => new CategoryReportItem(c.CategoryId, c.CategoryName,
                c.Incidents.Count(),
                c.Incidents.Count(i => i.StatusId == Resolved || i.StatusId == Closed)))
            .ToListAsync();
        return list.OrderByDescending(x => x.Total).ThenBy(x => x.CategoryId).ToList(); // sort in memory (small list)
    }

    // Every team: members, how many incidents it got, how many it completed.
    public async Task<IList<TeamReportItem>> GetByTeamAsync() =>
        await _db.ResponseTeams.AsNoTracking()
            .OrderBy(t => t.TeamName)
            .Select(t => new TeamReportItem(t.TeamId, t.TeamName, t.Department, t.IsAvailable,
                t.Members.Count(),
                t.Assignments.Count(),
                t.Assignments.Count(a => a.AssignmentStatus == ResQ.Domain.Enums.AssignmentStatus.Completed)))
            .ToListAsync();

    // Numbers for the charts (Day 17).
    public async Task<AnalyticsResponse> GetAnalyticsAsync()
    {
        var rows = await _db.Incidents.AsNoTracking()
            .Select(i => new { i.CreatedAt, i.StatusId, Status = i.Status!.StatusName, Category = i.Category!.CategoryName,
                               Priority = i.Priority != null ? i.Priority.PriorityName : "Not set", i.Latitude, i.Longitude, i.Address })
            .ToListAsync();

        static IList<ChartItem> Group<T>(IEnumerable<T> source, Func<T, string> key) =>
            source.GroupBy(key).Select(g => new ChartItem(g.Key, g.Count())).OrderByDescending(x => x.Value).ToList();

        var today = DateTime.UtcNow.Date;
        var daily = Enumerable.Range(0, 14).Select(k => today.AddDays(k - 13))
            .Select(d => new ChartItem(d.ToString("dd MMM", System.Globalization.CultureInfo.InvariantCulture), rows.Count(r => r.CreatedAt.Date == d))).ToList();
        var thisWeek = today.AddDays(-(((int)today.DayOfWeek + 6) % 7)); // Monday
        var weekly = Enumerable.Range(0, 8).Select(k => thisWeek.AddDays(7 * (k - 7)))
            .Select(w => new ChartItem(w.ToString("dd MMM", System.Globalization.CultureInfo.InvariantCulture), rows.Count(r => r.CreatedAt >= w && r.CreatedAt < w.AddDays(7)))).ToList();
        var thisMonth = new DateTime(today.Year, today.Month, 1);
        var monthly = Enumerable.Range(0, 12).Select(k => thisMonth.AddMonths(k - 11))
            .Select(m => new ChartItem(m.ToString("MMM yy", System.Globalization.CultureInfo.InvariantCulture), rows.Count(r => r.CreatedAt.Year == m.Year && r.CreatedAt.Month == m.Month))).ToList();

        // Places: nearby points (about 1 km) count as one area.
        var byLocation = rows.GroupBy(r => (Lat: Math.Round(r.Latitude, 2), Lng: Math.Round(r.Longitude, 2)))
            .Select(g => new ChartItem(Area(g.Select(x => x.Address).FirstOrDefault(a => !string.IsNullOrWhiteSpace(a)), g.Key.Lat, g.Key.Lng), g.Count()))
            .GroupBy(x => x.Label).Select(g => new ChartItem(g.Key, g.Sum(x => x.Value))) // same name = same place
            .OrderByDescending(x => x.Value).Take(8).ToList();

        // Average time from the report to the first "Resolved".
        var resolved = await _db.IncidentUpdates.AsNoTracking().Where(u => u.Status == "Resolved")
            .GroupBy(u => u.IncidentId).Select(g => new { Id = g.Key, At = g.Min(x => x.CreatedAt) })
            .Join(_db.Incidents, u => u.Id, i => i.IncidentId, (u, i) => new { i.CreatedAt, u.At }).ToListAsync();
        double? average = resolved.Count == 0 ? null : Math.Round(resolved.Average(x => (x.At - x.CreatedAt).TotalHours), 2);

        var teams = await _db.ResponseTeams.AsNoTracking().OrderBy(t => t.TeamName)
            .Select(t => new TeamWorkloadItem(t.TeamName, t.IsAvailable,
                t.Assignments.Count(a => a.AssignmentStatus != ResQ.Domain.Enums.AssignmentStatus.Completed),
                t.Assignments.Count(a => a.AssignmentStatus == ResQ.Domain.Enums.AssignmentStatus.Completed))).ToListAsync();

        var done = rows.Count(r => r.StatusId == Resolved || r.StatusId == Closed);
        return new AnalyticsResponse(Group(rows, r => r.Category), Group(rows, r => r.Priority), Group(rows, r => r.Status),
            done, rows.Count - done, byLocation, daily, weekly, monthly, teams, average);
    }

    private static string Area(string? address, decimal lat, decimal lng)
    {
        var first = address?.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        return string.IsNullOrEmpty(first) ? FormattableString.Invariant($"{lat}, {lng}") : (first.Length > 24 ? first[..24] : first);
    }

    // All incidents as a CSV text (opens in Excel).
    public async Task<string> ExportCsvAsync(DateTime? from, DateTime? to)
    {
        var query = _db.Incidents.AsNoTracking();
        if (from is not null) query = query.Where(i => i.CreatedAt >= from.Value.Date);
        if (to is not null) { var end = to.Value.Date.AddDays(1); query = query.Where(i => i.CreatedAt < end); }
        var rows = await query.OrderByDescending(i => i.CreatedAt)
            .Select(i => new { i.ReferenceNumber, i.Title, i.Description, Category = i.Category!.CategoryName, Priority = i.Priority != null ? i.Priority.PriorityName : "",
                               Status = i.Status!.StatusName, i.Address, i.Latitude, i.Longitude, i.CreatedAt }).ToListAsync();

        var csv = new System.Text.StringBuilder();
        csv.AppendLine(Csv.Row("Reference", "Title", "Description", "Category", "Priority", "Status", "Address", "Latitude", "Longitude", "Created (UTC)"));
        foreach (var r in rows)
            csv.AppendLine(Csv.Row(r.ReferenceNumber, r.Title, r.Description, r.Category, r.Priority, r.Status, r.Address, r.Latitude, r.Longitude, r.CreatedAt.ToString("yyyy-MM-dd HH:mm")));
        return csv.ToString();
    }
}
