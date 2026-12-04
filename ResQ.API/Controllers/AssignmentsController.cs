using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ResQ.Application.Common;
using ResQ.Application.DTOs.Assignments;
using ResQ.Application.Interfaces;
using ResQ.Infrastructure.Data;

namespace ResQ.API.Controllers;

// Giving incidents to teams, and the team's work: acknowledge -> progress -> complete.
[ApiController]
[Route("api/assignments")]
[Authorize]
public class AssignmentsController : ControllerBase
{
    private readonly IWorkflowService _workflow;
    private readonly IIncidentService _incidents;
    private readonly IIncidentEvents _events;

    public AssignmentsController(IWorkflowService workflow, IIncidentService incidents, IIncidentEvents events)
    {
        _workflow = workflow;
        _incidents = incidents;
        _events = events;
    }

    private string UserId => User.FindFirst("sub")!.Value;

    // POST /api/assignments – Admin gives an approved incident to an available team.
    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Create(CreateAssignmentRequest request)
    {
        var result = await _workflow.AssignAsync(request.IncidentId, request.TeamId, UserId);
        if (result.Status != ResultStatus.Ok) return Error(result);
        await _events.TeamAssignedAsync(request.IncidentId, request.TeamId);
        await _events.StatusChangedAsync(request.IncidentId, "Assigned");
        return StatusCode(StatusCodes.Status201Created, result.Data);
    }

    // GET /api/assignments?status=Assigned – all assignments (Admin).
    [HttpGet]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> GetAll([FromQuery] string? status) => Ok(await _workflow.GetAllAssignmentsAsync(status));

    // GET /api/assignments/my – assignments of my team(s).
    [HttpGet("my")]
    [Authorize(Roles = Roles.ResponseTeam)]
    public async Task<IActionResult> My() => Ok(await _workflow.GetMyAssignmentsAsync(UserId));

    // PATCH /api/assignments/{id}/acknowledge – "we got it".
    [HttpPatch("{id:int}/acknowledge")]
    [Authorize(Roles = Roles.ResponseTeam)]
    public async Task<IActionResult> Acknowledge(int id) => Result(await _workflow.AcknowledgeAsync(id, UserId));

    // POST /api/assignments/{id}/progress – a progress note (incident becomes InProgress).
    [HttpPost("{id:int}/progress")]
    [Authorize(Roles = Roles.ResponseTeam)]
    public async Task<IActionResult> Progress(int id, AssignmentNoteRequest request)
    {
        var result = await _workflow.AddProgressAsync(id, UserId, request.Note);
        if (result.Status == ResultStatus.Ok) await _events.StatusChangedAsync(result.Data!.IncidentId, "InProgress");
        return Result(result);
    }

    // POST /api/assignments/{id}/photos – completion / progress photo (jpg/png/webp, max 5 MB).
    [HttpPost("{id:int}/photos")]
    [Authorize(Roles = Roles.ResponseTeam)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> Photo(int id, IFormFile file)
    {
        var check = await _workflow.GetIncidentIdForMemberAsync(id, UserId);
        if (check.Status != ResultStatus.Ok) return Error(check);

        await using var stream = file.OpenReadStream();
        var result = await _incidents.AddImageAsync(check.Data, UserId, isAdmin: true, stream, file.FileName, file.Length);
        if (result.Status != ResultStatus.Ok) return Error(result);
        return StatusCode(StatusCodes.Status201Created, result.Data);
    }

    // PATCH /api/assignments/{id}/complete – work finished (incident becomes Resolved, team is free again).
    [HttpPatch("{id:int}/complete")]
    [Authorize(Roles = Roles.ResponseTeam)]
    public async Task<IActionResult> Complete(int id, AssignmentNoteRequest request)
    {
        var result = await _workflow.CompleteAsync(id, UserId, request.Note);
        if (result.Status == ResultStatus.Ok) await _events.StatusChangedAsync(result.Data!.IncidentId, "Resolved");
        return Result(result);
    }

    private IActionResult Result<T>(ServiceResult<T> r) => r.Status == ResultStatus.Ok ? Ok(r.Data) : Error(r);

    private IActionResult Error<T>(ServiceResult<T> r) => r.Status switch
    {
        ResultStatus.NotFound => NotFound(new { message = r.Message }),
        ResultStatus.Forbidden => StatusCode(StatusCodes.Status403Forbidden, new { message = r.Message }),
        _ => BadRequest(new { message = r.Message })
    };
}
