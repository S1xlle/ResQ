using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ResQ.Application.DTOs.Assignments;
using ResQ.Application.DTOs.Incidents;
using ResQ.Application.DTOs.Teams;
using ResQ.Web.Services;

namespace ResQ.Web.Controllers;

public class AssignmentVm
{
    public AssignmentResponse Assignment { get; set; } = null!;
    public IncidentResponse? Incident { get; set; }
    public IList<IncidentHistoryItem> History { get; set; } = new List<IncidentHistoryItem>();
    public IList<IncidentImageResponse> Images { get; set; } = new List<IncidentImageResponse>();
    public string ApiBase { get; set; } = "";
}

// Response team: my assignments -> acknowledge -> progress (+ photos) -> complete.
[Authorize(Roles = "ResponseTeam")]
public class TeamController : Controller
{
    private readonly ApiClient _api;
    private readonly IConfiguration _config;

    public TeamController(ApiClient api, IConfiguration config)
    {
        _api = api;
        _config = config;
    }

    public async Task<IActionResult> Index()
    {
        var r = await _api.GetAsync<List<AssignmentResponse>>("api/assignments/my");
        if (!r.Ok) TempData["Error"] = r.Error;
        return View(r.Data ?? new List<AssignmentResponse>());
    }

    public async Task<IActionResult> Assignment(int id)
    {
        var all = await _api.GetAsync<List<AssignmentResponse>>("api/assignments/my");
        var a = all.Data?.FirstOrDefault(x => x.Id == id);
        if (a is null) { TempData["Error"] = "Assignment not found."; return RedirectToAction(nameof(Index)); }

        var incident = await _api.GetAsync<IncidentResponse>($"api/incidents/{a.IncidentId}");
        var history = await _api.GetAsync<List<IncidentHistoryItem>>($"api/incidents/{a.IncidentId}/history");
        var images = await _api.GetAsync<List<IncidentImageResponse>>($"api/incidents/{a.IncidentId}/images");
        return View(new AssignmentVm
        {
            Assignment = a, Incident = incident.Data, History = history.Data ?? new(), Images = images.Data ?? new(),
            ApiBase = _config["Api:BaseUrl"]!.TrimEnd('/')
        });
    }

    [HttpPost]
    public async Task<IActionResult> Acknowledge(int id) =>
        Done(await _api.PatchAsync<AssignmentResponse>($"api/assignments/{id}/acknowledge", null), id, "Assignment acknowledged.");

    [HttpPost]
    public async Task<IActionResult> Progress(int id, string note) =>
        Done(await _api.PostAsync<AssignmentResponse>($"api/assignments/{id}/progress", new { note }), id, "Progress saved.");

    [HttpPost]
    public async Task<IActionResult> Complete(int id, string note) =>
        Done(await _api.PatchAsync<AssignmentResponse>($"api/assignments/{id}/complete", new { note }), id, "Work completed. Thank you!");

    [HttpPost]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> Photo(int id, IFormFile? photo)
    {
        if (photo is null || photo.Length == 0) { TempData["Error"] = "Choose a photo first."; return RedirectToAction(nameof(Assignment), new { id }); }
        return Done(await _api.PostFileAsync<IncidentImageResponse>($"api/assignments/{id}/photos", photo), id, "Photo uploaded.");
    }

    // The phone shares the team's GPS position (JavaScript).
    [HttpPost]
    public async Task<IActionResult> Location([FromBody] LocationRequest request)
    {
        var r = await _api.PostAsync<object>("api/teams/my-location", request);
        return r.Ok ? NoContent() : StatusCode(r.Status, new { message = r.Error });
    }

    // Live tracking data for an incident (JavaScript).
    [HttpGet]
    public async Task<IActionResult> Tracking(int id)
    {
        var r = await _api.GetAsync<TrackingResponse>($"api/incidents/{id}/tracking");
        return r.Ok ? Json(r.Data) : StatusCode(r.Status, new { message = r.Error });
    }

    private IActionResult Done<T>(ApiResult<T> r, int id, string success)
    {
        TempData[r.Ok ? "Success" : "Error"] = r.Ok ? success : r.Error;
        return RedirectToAction(nameof(Assignment), new { id });
    }
}
