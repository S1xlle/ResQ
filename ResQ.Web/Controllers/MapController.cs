using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ResQ.Application.DTOs.Categories;
using ResQ.Application.DTOs.Maps;
using ResQ.Web.Services;

namespace ResQ.Web.Controllers;

// The incidents map (Leaflet + OpenStreetMap). Staff see all incidents, citizens see their own.
[Authorize]
public class MapController : Controller
{
    private readonly ApiClient _api;
    public MapController(ApiClient api) => _api = api;

    public async Task<IActionResult> Index()
    {
        var c = await _api.GetAsync<List<CategoryResponse>>("api/categories");
        return View(c.Data ?? new List<CategoryResponse>());
    }

    // Points for the map (JavaScript), with filters.
    [HttpGet]
    public async Task<IActionResult> Data(int? priorityId, int? statusId, int? categoryId)
    {
        var q = new List<string>();
        if (priorityId is not null) q.Add("priorityId=" + priorityId);
        if (statusId is not null) q.Add("statusId=" + statusId);
        if (categoryId is not null) q.Add("categoryId=" + categoryId);
        var r = await _api.GetAsync<List<MapIncident>>("api/incidents/map" + (q.Count > 0 ? "?" + string.Join("&", q) : ""));
        return r.Ok ? Json(r.Data) : BadRequest(new { message = r.Error });
    }
}
