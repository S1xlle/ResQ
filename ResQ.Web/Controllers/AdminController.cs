using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ResQ.Application.Common;
using ResQ.Application.DTOs.Ai;
using ResQ.Application.DTOs.Audit;
using ResQ.Application.DTOs.Categories;
using ResQ.Application.DTOs.Incidents;
using ResQ.Application.DTOs.Maps;
using ResQ.Application.DTOs.Reports;
using ResQ.Application.DTOs.Teams;
using ResQ.Application.DTOs.Users;
using ResQ.Web.Services;

namespace ResQ.Web.Controllers;

public class AdminDashboardVm
{
    public DashboardResponse? Dashboard { get; set; }
    public IList<AuditLogResponse> RecentActivity { get; set; } = new List<AuditLogResponse>();
    public IList<CategoryReportItem> ByCategory { get; set; } = new List<CategoryReportItem>();
}

public class AdminIncidentsVm
{
    public PagedResult<IncidentResponse>? Result { get; set; }
    public IncidentQuery Query { get; set; } = new();
    public IList<CategoryResponse> Categories { get; set; } = new List<CategoryResponse>();
}

public class AdminReviewVm
{
    public IncidentResponse Incident { get; set; } = null!;
    public IList<IncidentHistoryItem> History { get; set; } = new List<IncidentHistoryItem>();
    public IList<IncidentImageResponse> Images { get; set; } = new List<IncidentImageResponse>();
    public IList<AiAnalysisResponse> Analyses { get; set; } = new List<AiAnalysisResponse>();
    public IList<DuplicateCandidate> Duplicates { get; set; } = new List<DuplicateCandidate>();
    public IList<TeamResponse> AvailableTeams { get; set; } = new List<TeamResponse>();
    public IList<NearestTeamResponse> Nearest { get; set; } = new List<NearestTeamResponse>();
    public IList<CategoryResponse> Categories { get; set; } = new List<CategoryResponse>();
    public string ApiBase { get; set; } = "";
}

public class AdminTeamsVm
{
    public IList<TeamResponse> Teams { get; set; } = new List<TeamResponse>();
    public IList<UserResponse> TeamUsers { get; set; } = new List<UserResponse>();
}

// Administrator command center.
[Authorize(Roles = "Admin")]
public class AdminController : Controller
{
    private readonly ApiClient _api;
    private readonly IConfiguration _config;

    public AdminController(ApiClient api, IConfiguration config)
    {
        _api = api;
        _config = config;
    }

    // ---------- Dashboard ----------
    public async Task<IActionResult> Index()
    {
        var d = await _api.GetAsync<DashboardResponse>("api/reports/dashboard");
        if (!d.Ok) TempData["Error"] = d.Error;
        var a = await _api.GetAsync<PagedResult<AuditLogResponse>>("api/audit-logs?pageSize=8");
        var cat = await _api.GetAsync<List<CategoryReportItem>>("api/reports/categories");
        return View(new AdminDashboardVm { Dashboard = d.Data, RecentActivity = a.Data?.Items ?? new List<AuditLogResponse>(), ByCategory = cat.Data ?? new() });
    }

    // ---------- Reports (charts + CSV) ----------
    public async Task<IActionResult> Analytics()
    {
        var r = await _api.GetAsync<AnalyticsResponse>("api/reports/analytics");
        if (!r.Ok) TempData["Error"] = r.Error;
        return View(r.Data);
    }

    // ---------- Risk forecast (where problems will likely happen next) ----------
    public async Task<IActionResult> Risk()
    {
        var r = await _api.GetAsync<ResQ.Application.DTOs.Community.RiskForecast>("api/reports/risk");
        if (!r.Ok) TempData["Error"] = r.Error;
        return View(r.Data);
    }

    public async Task<IActionResult> ExportCsv()
    {
        var r = await _api.GetBytesAsync("api/reports/export?format=csv");
        if (!r.Ok) { TempData["Error"] = r.Error; return RedirectToAction(nameof(Analytics)); }
        return File(r.Data!, "text/csv", $"resq-incidents-{DateTime.UtcNow:yyyyMMdd}.csv");
    }

    // ---------- Incidents list ----------
    public async Task<IActionResult> Incidents([FromQuery] IncidentQuery q)
    {
        if (q.Page < 1) q.Page = 1;
        if (q.PageSize is < 1 or > 50) q.PageSize = 10;
        var parts = new List<string> { "page=" + q.Page, "pageSize=" + q.PageSize };
        if (!string.IsNullOrWhiteSpace(q.Search)) parts.Add("search=" + Uri.EscapeDataString(q.Search));
        if (q.CategoryId is not null) parts.Add("categoryId=" + q.CategoryId);
        if (q.PriorityId is not null) parts.Add("priorityId=" + q.PriorityId);
        if (q.StatusId is not null) parts.Add("statusId=" + q.StatusId);
        if (q.Overdue == true) parts.Add("overdue=true");
        parts.AddRange(q.StatusIds.Select(s => "statusIds=" + s));
        parts.AddRange(q.PriorityIds.Select(p => "priorityIds=" + p));
        if (q.From is not null) parts.Add("from=" + q.From.Value.ToString("yyyy-MM-dd"));
        if (q.To is not null) parts.Add("to=" + q.To.Value.ToString("yyyy-MM-dd"));

        var r = await _api.GetAsync<PagedResult<IncidentResponse>>("api/incidents?" + string.Join("&", parts));
        if (!r.Ok) TempData["Error"] = r.Error;
        var c = await _api.GetAsync<List<CategoryResponse>>("api/categories");
        return View(new AdminIncidentsVm { Result = r.Data, Query = q, Categories = c.Data ?? new() });
    }

    // ---------- Incident review ----------
    public async Task<IActionResult> Review(int id)
    {
        var r = await _api.GetAsync<IncidentResponse>($"api/incidents/{id}");
        if (!r.Ok) { TempData["Error"] = r.Error; return RedirectToAction(nameof(Incidents)); }
        var vm = new AdminReviewVm { Incident = r.Data!, ApiBase = _config["Api:BaseUrl"]!.TrimEnd('/') };
        vm.History = (await _api.GetAsync<List<IncidentHistoryItem>>($"api/incidents/{id}/history")).Data ?? new();
        vm.Images = (await _api.GetAsync<List<IncidentImageResponse>>($"api/incidents/{id}/images")).Data ?? new();
        vm.Analyses = (await _api.GetAsync<List<AiAnalysisResponse>>($"api/ai/analysis/{id}")).Data ?? new();
        vm.Duplicates = (await _api.GetAsync<List<DuplicateCandidate>>($"api/ai/duplicates/{id}")).Data ?? new();
        vm.AvailableTeams = (await _api.GetAsync<List<TeamResponse>>("api/teams?available=true")).Data ?? new();
        vm.Nearest = (await _api.GetAsync<List<NearestTeamResponse>>($"api/teams/nearest?incidentId={id}")).Data ?? new();
        vm.Categories = (await _api.GetAsync<List<CategoryResponse>>("api/categories")).Data ?? new();
        return View(vm);
    }

    [HttpPost] public async Task<IActionResult> Approve(int id, string? note) => Back(await _api.PatchAsync<IncidentResponse>($"api/incidents/{id}/approve", new { note }), id, "Incident approved.");
    [HttpPost] public async Task<IActionResult> Reject(int id, string reason) => Back(await _api.PatchAsync<IncidentResponse>($"api/incidents/{id}/reject", new { reason }), id, "Incident rejected.");
    [HttpPost] public async Task<IActionResult> Close(int id, string? note) => Back(await _api.PatchAsync<IncidentResponse>($"api/incidents/{id}/close", new { note }), id, "Incident closed.");
    [HttpPost] public async Task<IActionResult> Priority(int id, int priorityId) => Back(await _api.PatchAsync<IncidentResponse>($"api/incidents/{id}/priority", new { priorityId }), id, "Priority changed.");
    [HttpPost] public async Task<IActionResult> Category(int id, int categoryId) => Back(await _api.PatchAsync<IncidentResponse>($"api/incidents/{id}/category", new { categoryId }), id, "Category changed.");
    [HttpPost] public async Task<IActionResult> Assign(int id, int teamId) => Back(await _api.PostAsync<object>("api/assignments", new { incidentId = id, teamId }), id, "Team assigned.");
    [HttpPost] public async Task<IActionResult> Analyze(int id) => Back(await _api.PostAsync<FullAnalysisResult>("api/ai/analyze", new { incidentId = id }), id, "AI analysis finished.");

    [HttpPost]
    public async Task<IActionResult> DeleteIncident(int id)
    {
        var r = await _api.DeleteAsync($"api/incidents/{id}");
        TempData[r.Ok ? "Success" : "Error"] = r.Ok ? "Incident deleted." : r.Error;
        return r.Ok ? RedirectToAction(nameof(Incidents)) : RedirectToAction(nameof(Review), new { id });
    }

    // Live tracking data (JavaScript).
    [HttpGet]
    public async Task<IActionResult> Tracking(int id)
    {
        var r = await _api.GetAsync<TrackingResponse>($"api/incidents/{id}/tracking");
        return r.Ok ? Json(r.Data) : StatusCode(r.Status, new { message = r.Error });
    }

    // ---------- Categories ----------
    public async Task<IActionResult> Categories() =>
        View((await _api.GetAsync<List<CategoryResponse>>("api/categories")).Data ?? new List<CategoryResponse>());

    [HttpPost]
    public async Task<IActionResult> SaveCategory(int? id, string name, string? description, bool isActive = true)
    {
        var body = new { name, description, isActive };
        var r = id is null ? await _api.PostAsync<CategoryResponse>("api/categories", body) : await _api.PutAsync<CategoryResponse>($"api/categories/{id}", body);
        TempData[r.Ok ? "Success" : "Error"] = r.Ok ? "Category saved." : r.Error;
        return RedirectToAction(nameof(Categories));
    }

    [HttpPost]
    public async Task<IActionResult> DisableCategory(int id)
    {
        var r = await _api.DeleteAsync($"api/categories/{id}");
        TempData[r.Ok ? "Success" : "Error"] = r.Ok ? "Category deactivated." : r.Error;
        return RedirectToAction(nameof(Categories));
    }

    // ---------- Teams ----------
    public async Task<IActionResult> Teams()
    {
        var teams = await _api.GetAsync<List<TeamResponse>>("api/teams");
        var users = await _api.GetAsync<List<UserResponse>>("api/users");
        return View(new AdminTeamsVm
        {
            Teams = teams.Data ?? new(),
            TeamUsers = users.Data?.Where(u => u.Roles.Contains("ResponseTeam")).ToList() ?? new()
        });
    }

    [HttpPost]
    public async Task<IActionResult> SaveTeam(int? id, string teamName, string department, string? description, string? station)
    {
        var st = ResQ.Web.Models.Ui.Stations.FirstOrDefault(x => x.Name == station);
        var body = new { teamName, department, description, baseLatitude = st.Name is null ? (decimal?)null : st.Lat, baseLongitude = st.Name is null ? (decimal?)null : st.Lng };
        var r = id is null ? await _api.PostAsync<TeamResponse>("api/teams", body) : await _api.PutAsync<TeamResponse>($"api/teams/{id}", body);
        TempData[r.Ok ? "Success" : "Error"] = r.Ok ? "Team saved." : r.Error;
        return RedirectToAction(nameof(Teams));
    }

    [HttpPost]
    public async Task<IActionResult> AddMember(int id, string userId)
    {
        var r = await _api.PostAsync<TeamResponse>($"api/teams/{id}/members", new { userId });
        TempData[r.Ok ? "Success" : "Error"] = r.Ok ? "Member added." : r.Error;
        return RedirectToAction(nameof(Teams));
    }

    [HttpPost]
    public async Task<IActionResult> RemoveMember(int id, string userId)
    {
        var r = await _api.DeleteAsync($"api/teams/{id}/members/{Uri.EscapeDataString(userId)}");
        TempData[r.Ok ? "Success" : "Error"] = r.Ok ? "Member removed." : r.Error;
        return RedirectToAction(nameof(Teams));
    }

    [HttpPost]
    public async Task<IActionResult> TeamAvailability(int id, bool isAvailable)
    {
        var r = await _api.PatchAsync<TeamResponse>($"api/teams/{id}/availability", new { isAvailable });
        TempData[r.Ok ? "Success" : "Error"] = r.Ok ? "Availability changed." : r.Error;
        return RedirectToAction(nameof(Teams));
    }

    // ---------- Users ----------
    public async Task<IActionResult> Users() =>
        View((await _api.GetAsync<List<UserResponse>>("api/users")).Data ?? new List<UserResponse>());

    [HttpPost]
    public async Task<IActionResult> UserStatus(string id, bool isActive)
    {
        var r = await _api.PatchAsync<UserResponse>($"api/users/{Uri.EscapeDataString(id)}/status", new { isActive });
        TempData[r.Ok ? "Success" : "Error"] = r.Ok ? (isActive ? "User activated." : "User deactivated.") : r.Error;
        return RedirectToAction(nameof(Users));
    }

    // ---------- Audit logs ----------
    public async Task<IActionResult> Audit(int page = 1)
    {
        var r = await _api.GetAsync<PagedResult<AuditLogResponse>>($"api/audit-logs?page={Math.Max(1, page)}&pageSize=25");
        if (!r.Ok) TempData["Error"] = r.Error;
        return View(r.Data);
    }

    private IActionResult Back<T>(ApiResult<T> r, int id, string success)
    {
        TempData[r.Ok ? "Success" : "Error"] = r.Ok ? success : r.Error;
        return RedirectToAction(nameof(Review), new { id });
    }
}
