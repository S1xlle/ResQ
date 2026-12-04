using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ResQ.Application.Common;
using ResQ.Application.DTOs.Incidents;
using ResQ.Application.Interfaces;
using ResQ.Infrastructure.Data;

namespace ResQ.API.Controllers;

// The "door" (waiter) for incidents. It takes the request and gives it to IncidentService (the kitchen).
// Everyone must be logged in. All routes start with /api/incidents
[ApiController]
[Route("api/incidents")]
[Authorize]
public class IncidentsController : ControllerBase
{
    private readonly IIncidentService _incidents;
    private readonly IWorkflowService _workflow;
    private readonly IAnalysisQueue _analysis;
    private readonly IIncidentEvents _events;
    private readonly IDispatchService _dispatch;

    public IncidentsController(IIncidentService incidents, IWorkflowService workflow, IAnalysisQueue analysis, IIncidentEvents events, IDispatchService dispatch)
    {
        _dispatch = dispatch;
        _incidents = incidents;
        _workflow = workflow;
        _analysis = analysis;
        _events = events;
    }

    private string UserId => User.FindFirst("sub")!.Value;
    private bool IsAdmin => User.IsInRole(Roles.Admin);
    private bool IsStaff => User.IsInRole(Roles.Admin) || User.IsInRole(Roles.ResponseTeam);

    // POST /api/incidents – report a new incident. Returns the reference number.
    [HttpPost]
    public async Task<IActionResult> Create(CreateIncidentRequest request)
    {
        var result = await _incidents.CreateAsync(request, UserId);
        if (result.Status != ResultStatus.Ok) return ToError(result);

        _analysis.Enqueue(result.Data!.Id);                    // AI analysis runs automatically in the background
        await _events.IncidentSubmittedAsync(result.Data.Id);  // notify the admins + email the citizen
        return CreatedAtAction(nameof(GetById), new { id = result.Data!.Id }, result.Data); // 201
    }

    // GET /api/incidents/my-reports – the incidents I reported.
    [HttpGet("my-reports")]
    public async Task<IActionResult> MyReports() => Ok(await _incidents.GetMyReportsAsync(UserId));

    // GET /api/incidents?search=&categoryId=&priorityId=&statusId=&from=&to=&page=&pageSize=
    // Search, filter and pages (Admin and Response Team only).
    [HttpGet]
    [Authorize(Roles = Roles.Admin + "," + Roles.ResponseTeam)]
    public async Task<IActionResult> Search([FromQuery] IncidentQuery query) => ToAction(await _incidents.SearchAsync(query));

    // GET /api/incidents/map?priorityId=&statusId=&categoryId= – points for the map.
    [HttpGet("map")]
    public async Task<IActionResult> Map([FromQuery] ResQ.Application.DTOs.Maps.MapQuery query) =>
        Ok(await _incidents.GetMapAsync(query, UserId, IsStaff));

    // GET /api/incidents/{id}/tracking – where the team is and when it arrives (owner or staff).
    [HttpGet("{id:int}/tracking")]
    public async Task<IActionResult> Tracking(int id) => ToAction(await _dispatch.GetTrackingAsync(id, UserId, IsStaff));

    // GET /api/incidents/{id} – one incident (the owner, or staff).
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id) => ToAction(await _incidents.GetByIdAsync(id, UserId, IsStaff));

    // GET /api/incidents/{id}/history – status changes (IncidentUpdates).
    [HttpGet("{id:int}/history")]
    public async Task<IActionResult> History(int id) => ToAction(await _incidents.GetHistoryAsync(id, UserId, IsStaff));

    // PUT /api/incidents/{id} – edit my incident (only while New).
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, UpdateIncidentRequest request) =>
        ToAction(await _incidents.UpdateAsync(id, request, UserId));

    // PATCH /api/incidents/{id}/status – change the status (Admin only).
    [HttpPatch("{id:int}/status")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> UpdateStatus(int id, UpdateIncidentStatusRequest request)
    {
        var result = await _incidents.UpdateStatusAsync(id, request, UserId);
        if (result.Status == ResultStatus.Ok) await _events.StatusChangedAsync(id, result.Data!.StatusName);
        return ToAction(result);
    }

    // ---------- Admin review (Day 11) ----------

    // PATCH /api/incidents/{id}/approve – New/UnderReview -> Approved.
    [HttpPatch("{id:int}/approve")]
    [Authorize(Roles = Roles.Admin)]
    public Task<IActionResult> Approve(int id, ResQ.Application.DTOs.Assignments.ReviewNoteRequest request) =>
        StatusStep(_workflow.ApproveAsync(id, UserId, request.Note), id);

    // PATCH /api/incidents/{id}/reject – New/UnderReview -> Rejected (with a reason).
    [HttpPatch("{id:int}/reject")]
    [Authorize(Roles = Roles.Admin)]
    public Task<IActionResult> Reject(int id, ResQ.Application.DTOs.Assignments.RejectRequest request) =>
        StatusStep(_workflow.RejectAsync(id, UserId, request.Reason), id);

    // PATCH /api/incidents/{id}/close – Resolved -> Closed.
    [HttpPatch("{id:int}/close")]
    [Authorize(Roles = Roles.Admin)]
    public Task<IActionResult> Close(int id, ResQ.Application.DTOs.Assignments.ReviewNoteRequest request) =>
        StatusStep(_workflow.CloseAsync(id, UserId, request.Note), id);

    // PATCH /api/incidents/{id}/priority – the admin overrides the (AI) priority. 1=Low 2=Medium 3=High 4=Critical
    [HttpPatch("{id:int}/priority")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Priority(int id, ResQ.Application.DTOs.Assignments.ChangePriorityRequest request) =>
        ToAction(await _workflow.ChangePriorityAsync(id, UserId, request.PriorityId));

    // PATCH /api/incidents/{id}/category – the admin overrides the category (e.g. after the AI suggestion).
    [HttpPatch("{id:int}/category")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Category(int id, ResQ.Application.DTOs.Assignments.ChangeCategoryRequest request) =>
        ToAction(await _workflow.ChangeCategoryAsync(id, UserId, request.CategoryId));

    private async Task<IActionResult> StatusStep(Task<ServiceResult<IncidentResponse>> step, int id)
    {
        var result = await step;
        if (result.Status == ResultStatus.Ok) await _events.StatusChangedAsync(id, result.Data!.StatusName);
        return ToAction(result);
    }

    // DELETE /api/incidents/{id} – delete my incident (only while New). Admin can delete any.
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await _incidents.DeleteAsync(id, UserId, IsAdmin);
        return result.Status == ResultStatus.Ok ? NoContent() : ToError(result); // 204
    }

    // POST /api/incidents/{id}/images – add a photo (jpg/png/webp, max 5 MB). Owner or Admin.
    [HttpPost("{id:int}/images")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> UploadImage(int id, IFormFile file)
    {
        await using var stream = file.OpenReadStream();
        var result = await _incidents.AddImageAsync(id, UserId, IsAdmin, stream, file.FileName, file.Length);
        if (result.Status != ResultStatus.Ok) return ToError(result);
        return StatusCode(StatusCodes.Status201Created, result.Data); // 201
    }

    // GET /api/incidents/{id}/images – the photos of an incident.
    [HttpGet("{id:int}/images")]
    public async Task<IActionResult> GetImages(int id) => ToAction(await _incidents.GetImagesAsync(id, UserId, IsStaff));

    // Turns the kitchen's answer into an HTTP code: 200, 404, 403 or 400.
    private IActionResult ToAction<T>(ServiceResult<T> result) =>
        result.Status == ResultStatus.Ok ? Ok(result.Data) : ToError(result);

    private IActionResult ToError<T>(ServiceResult<T> result) => result.Status switch
    {
        ResultStatus.NotFound => NotFound(new { message = result.Message }),
        ResultStatus.Forbidden => StatusCode(StatusCodes.Status403Forbidden, new { message = result.Message }),
        _ => BadRequest(new { message = result.Message })
    };
}
