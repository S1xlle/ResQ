using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ResQ.Application.Interfaces;

namespace ResQ.API.Controllers;

// Address -> coordinates, and coordinates -> address (OpenStreetMap Nominatim).
[ApiController]
[Route("api/geocoding")]
[Authorize]
public class GeocodingController : ControllerBase
{
    private readonly IGeocodingService _geo;
    public GeocodingController(IGeocodingService geo) => _geo = geo;

    // GET /api/geocoding/search?q=Doha Corniche
    [HttpGet("search")]
    public async Task<IActionResult> Search([FromQuery, Required, MinLength(3), MaxLength(200)] string q) => Ok(await _geo.SearchAsync(q));

    // GET /api/geocoding/reverse?lat=25.28&lon=51.53
    [HttpGet("reverse")]
    public async Task<IActionResult> Reverse([FromQuery, Range(-90, 90)] decimal lat, [FromQuery, Range(-180, 180)] decimal lon)
    {
        var address = await _geo.ReverseAsync(lat, lon);
        return address is null ? NotFound(new { message = "No address found for this point." }) : Ok(new { address });
    }
}
