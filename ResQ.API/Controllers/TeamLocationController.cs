using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ResQ.Application.Common;
using ResQ.Application.DTOs.Teams;
using ResQ.Application.Interfaces;
using ResQ.Infrastructure.Data;

namespace ResQ.API.Controllers;

// The team member's phone shares its GPS position, so citizens and admins see the team coming (like a delivery app).
// Separate from TeamsController because that one is for the Admin only.
[ApiController]
[Route("api/teams")]
[Authorize(Roles = Roles.ResponseTeam)]
public class TeamLocationController : ControllerBase
{
    private readonly IDispatchService _dispatch;
    private readonly IIncidentEvents _events;

    public TeamLocationController(IDispatchService dispatch, IIncidentEvents events)
    {
        _dispatch = dispatch;
        _events = events;
    }

    // POST /api/teams/my-location – every few seconds while the team is on duty.
    [HttpPost("my-location")]
    public async Task<IActionResult> MyLocation(LocationRequest request)
    {
        var r = await _dispatch.UpdateMyLocationAsync(User.FindFirst("sub")!.Value, request.Latitude, request.Longitude);
        if (r.Status != ResultStatus.Ok) return StatusCode(StatusCodes.Status403Forbidden, new { message = r.Message });
        foreach (var teamId in r.Data!) await _events.TeamLocationChangedAsync(teamId); // the citizen sees the team move
        return NoContent();
    }
}
