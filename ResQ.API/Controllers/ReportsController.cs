using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ResQ.Application.Interfaces;
using ResQ.Infrastructure.Data;

namespace ResQ.API.Controllers;

// The admin's numbers and reports. Admin only.
[ApiController]
[Route("api/reports")]
[Authorize(Roles = Roles.Admin)]
public class ReportsController : ControllerBase
{
    private readonly IReportService _reports;

    public ReportsController(IReportService reports) => _reports = reports;

    // GET /api/reports/dashboard – totals, new, pending, under investigation, resolved,
    // high priority, team count and the 5 most recent incidents.
    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard() => Ok(await _reports.GetDashboardAsync());

    // GET /api/reports/monthly?year=2026 – incidents per month (empty year = this year).
    [HttpGet("monthly")]
    public async Task<IActionResult> Monthly([FromQuery] int? year)
    {
        var y = year ?? DateTime.UtcNow.Year;
        if (y < 2000 || y > 2100) return BadRequest(new { message = "Year must be between 2000 and 2100." });
        return Ok(await _reports.GetMonthlyAsync(y));
    }

    // GET /api/reports/categories – incidents per category.
    [HttpGet("categories")]
    public async Task<IActionResult> Categories() => Ok(await _reports.GetByCategoryAsync());

    // GET /api/reports/teams – the work of each response team.
    [HttpGet("teams")]
    public async Task<IActionResult> Teams() => Ok(await _reports.GetByTeamAsync());

    // GET /api/reports/analytics – data for the charts.
    [HttpGet("analytics")]
    public async Task<IActionResult> Analytics() => Ok(await _reports.GetAnalyticsAsync());

    // GET /api/reports/export?format=csv&from=&to= – download the incidents report.
    [HttpGet("export")]
    public async Task<IActionResult> Export([FromQuery] string format = "csv", [FromQuery] DateTime? from = null, [FromQuery] DateTime? to = null)
    {
        if (!format.Equals("csv", StringComparison.OrdinalIgnoreCase)) return BadRequest(new { message = "Only format=csv is supported." });
        if (from > to) return BadRequest(new { message = "'from' must be before 'to'." });
        var csv = await _reports.ExportCsvAsync(from, to);
        var bytes = System.Text.Encoding.UTF8.GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(csv)).ToArray(); // BOM: Arabic shows correctly in Excel
        return File(bytes, "text/csv", $"resq-incidents-{DateTime.UtcNow:yyyyMMdd}.csv");
    }
}
