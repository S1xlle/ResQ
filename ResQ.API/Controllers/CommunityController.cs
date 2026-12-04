using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ResQ.Application.Common;
using ResQ.Application.Interfaces;
using ResQ.Infrastructure.Data;

namespace ResQ.API.Controllers;

// Community features: live city pulse, "Me too", risk forecast.
[ApiController]
public class CommunityController : ControllerBase
{
    private readonly ICommunityService _community;
    public CommunityController(ICommunityService community) => _community = community;

    private string UserId => User.FindFirst("sub")!.Value;

    // GET /api/public/pulse – what is happening in the city now. No login (safe data only).
    [HttpGet("api/public/pulse")]
    [AllowAnonymous]
    public async Task<IActionResult> Pulse() => Ok(await _community.GetPulseAsync());

    // GET /api/incidents/nearby?latitude=&longitude= – open problems within 1 km (before sending a new report).
    [HttpGet("api/incidents/nearby")]
    [Authorize]
    public async Task<IActionResult> Nearby([FromQuery] decimal latitude, [FromQuery] decimal longitude)
    {
        if (latitude is < -90 or > 90 || longitude is < -180 or > 180) return BadRequest(new { message = "Invalid location." });
        return Ok(await _community.GetNearbyAsync(latitude, longitude, UserId));
    }

    // POST /api/incidents/{id}/confirm – "Me too" (citizens only, once per incident).
    [HttpPost("api/incidents/{id:int}/confirm")]
    [Authorize(Roles = Roles.Citizen)]
    public async Task<IActionResult> Confirm(int id)
    {
        var r = await _community.ConfirmAsync(id, UserId);
        return r.Status switch
        {
            ResultStatus.Ok => Ok(r.Data),
            ResultStatus.NotFound => NotFound(new { message = r.Message }),
            _ => BadRequest(new { message = r.Message })
        };
    }

    // GET /api/reports/risk – where problems are likely to happen next (Admin).
    [HttpGet("api/reports/risk")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Risk() => Ok(await _community.GetRiskForecastAsync());
}
