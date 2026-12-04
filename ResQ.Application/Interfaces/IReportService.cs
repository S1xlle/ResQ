using ResQ.Application.DTOs.Reports;

namespace ResQ.Application.Interfaces;

// The job list for statistics and reports (ReportService does the counting).
public interface IReportService
{
    Task<DashboardResponse> GetDashboardAsync();
    Task<IList<MonthlyReportItem>> GetMonthlyAsync(int year);
    Task<IList<CategoryReportItem>> GetByCategoryAsync();
    Task<IList<TeamReportItem>> GetByTeamAsync();
    Task<AnalyticsResponse> GetAnalyticsAsync();
    Task<string> ExportCsvAsync(DateTime? from, DateTime? to);
}
