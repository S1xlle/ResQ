using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ResQ.Application.DTOs.Ai;
using ResQ.Application.DTOs.Categories;
using ResQ.Application.DTOs.Incidents;
using ResQ.Application.DTOs.Maps;
using ResQ.Web.Services;

namespace ResQ.Web.Controllers;

public class ReportFormVm
{
    public int? Id { get; set; }
    [Required, MinLength(3), MaxLength(150)] public string Title { get; set; } = "";
    [Required, MinLength(5), MaxLength(2000)] public string Description { get; set; } = "";
    [Range(1, int.MaxValue, ErrorMessage = "Choose a category.")] [Display(Name = "Category")] public int CategoryId { get; set; }
    [Range(-90, 90, ErrorMessage = "Pick the location on the map.")] public decimal Latitude { get; set; }
    [Range(-180, 180)] public decimal Longitude { get; set; }
    [MaxLength(300)] public string? Address { get; set; }
    public IFormFile? Photo { get; set; }
    public IList<CategoryResponse> Categories { get; set; } = new List<CategoryResponse>();
}

public class ReportDetailsVm
{
    public IncidentResponse Incident { get; set; } = null!;
    public IList<IncidentHistoryItem> History { get; set; } = new List<IncidentHistoryItem>();
    public IList<IncidentImageResponse> Images { get; set; } = new List<IncidentImageResponse>();
    public string ApiBase { get; set; } = "";
}

// Citizen: report an incident and follow it.
[Authorize]
public class ReportsController : Controller
{
    private readonly ApiClient _api;
    private readonly IConfiguration _config;

    public ReportsController(ApiClient api, IConfiguration config)
    {
        _api = api;
        _config = config;
    }

    // My Reports
    public async Task<IActionResult> Index()
    {
        var r = await _api.GetAsync<List<IncidentResponse>>("api/incidents/my-reports");
        if (!r.Ok) TempData["Error"] = r.Error;
        return View(r.Data ?? new List<IncidentResponse>());
    }

    [HttpGet]
    // ?category=Fire or Smoke (from the home page) chooses the category already.
    public async Task<IActionResult> Create(string? category)
    {
        var vm = await WithCategories(new ReportFormVm());
        vm.CategoryId = vm.Categories.FirstOrDefault(c => c.Name.Equals(category, StringComparison.OrdinalIgnoreCase))?.Id ?? 0;
        return View(vm);
    }

    [HttpPost]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> Create(ReportFormVm vm)
    {
        if (vm.Latitude == 0 && vm.Longitude == 0) ModelState.AddModelError(nameof(vm.Latitude), "Pick the location on the map.");
        if (!ModelState.IsValid) return View(await WithCategories(vm));

        var r = await _api.PostAsync<IncidentResponse>("api/incidents",
            new { vm.Title, vm.Description, vm.CategoryId, vm.Latitude, vm.Longitude, vm.Address });
        if (!r.Ok) { ModelState.AddModelError("", r.Error!); return View(await WithCategories(vm)); }

        var message = $"Report sent! Your reference number is {r.Data!.ReferenceNumber}.";
        if (vm.Photo is { Length: > 0 })
        {
            var up = await _api.PostFileAsync<IncidentImageResponse>($"api/incidents/{r.Data.Id}/images", vm.Photo);
            message += up.Ok ? " Photo uploaded." : " The photo was not uploaded: " + up.Error;
        }
        TempData["Success"] = message;
        return RedirectToAction(nameof(Details), new { id = r.Data.Id });
    }

    public async Task<IActionResult> Details(int id)
    {
        var r = await _api.GetAsync<IncidentResponse>($"api/incidents/{id}");
        if (!r.Ok) { TempData["Error"] = r.Error; return RedirectToAction(nameof(Index)); }
        var history = await _api.GetAsync<List<IncidentHistoryItem>>($"api/incidents/{id}/history");
        var images = await _api.GetAsync<List<IncidentImageResponse>>($"api/incidents/{id}/images");
        return View(new ReportDetailsVm
        {
            Incident = r.Data!,
            History = history.Data ?? new(),
            Images = images.Data ?? new(),
            ApiBase = _config["Api:BaseUrl"]!.TrimEnd('/')
        });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var r = await _api.GetAsync<IncidentResponse>($"api/incidents/{id}");
        if (!r.Ok) { TempData["Error"] = r.Error; return RedirectToAction(nameof(Index)); }
        var i = r.Data!;
        return View(await WithCategories(new ReportFormVm
        {
            Id = i.Id, Title = i.Title, Description = i.Description, CategoryId = i.CategoryId,
            Latitude = i.Latitude, Longitude = i.Longitude, Address = i.Address
        }));
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, ReportFormVm vm)
    {
        if (!ModelState.IsValid) return View(await WithCategories(vm));
        var r = await _api.PutAsync<IncidentResponse>($"api/incidents/{id}",
            new { vm.Title, vm.Description, vm.CategoryId, vm.Latitude, vm.Longitude, vm.Address });
        if (!r.Ok) { ModelState.AddModelError("", r.Error!); return View(await WithCategories(vm)); }
        TempData["Success"] = "Report updated.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var r = await _api.DeleteAsync($"api/incidents/{id}");
        TempData[r.Ok ? "Success" : "Error"] = r.Ok ? "Report deleted." : r.Error;
        return r.Ok ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> AddPhoto(int id, IFormFile? photo)
    {
        if (photo is null || photo.Length == 0) TempData["Error"] = "Choose a photo first.";
        else
        {
            var r = await _api.PostFileAsync<IncidentImageResponse>($"api/incidents/{id}/images", photo);
            TempData[r.Ok ? "Success" : "Error"] = r.Ok ? "Photo uploaded." : r.Error;
        }
        return RedirectToAction(nameof(Details), new { id });
    }

    // "AI suggest" button (JavaScript): suggests a category from the title + description.
    [HttpPost]
    public async Task<IActionResult> Suggest([FromBody] AiTextRequest request)
    {
        var r = await _api.PostAsync<ClassificationResult>("api/ai/classify", new { request.Title, request.Description });
        return r.Ok ? Json(r.Data) : BadRequest(new { message = r.Error });
    }

    // "Snap to report" (JavaScript): the AI reads the photo and suggests what to write.
    [HttpPost]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> Snap(IFormFile? file)
    {
        if (file is null) return BadRequest(new { message = "Choose a photo." });
        var lang = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ar" ? "ar" : "en";
        var r = await _api.PostFileAsync<PhotoAnalysisResult>("api/ai/photo?lang=" + lang, file);
        return r.Ok ? Json(r.Data) : StatusCode(r.Status == 0 ? 400 : r.Status, new { message = r.Error });
    }

    // Live tracking data (JavaScript).
    [HttpGet]
    public async Task<IActionResult> Tracking(int id)
    {
        var r = await _api.GetAsync<ResQ.Application.DTOs.Teams.TrackingResponse>($"api/incidents/{id}/tracking");
        return r.Ok ? Json(r.Data) : StatusCode(r.Status, new { message = r.Error });
    }

    // Address search for the map (JavaScript).
    [HttpGet]
    public async Task<IActionResult> Geocode(string q)
    {
        var r = await _api.GetAsync<List<GeocodeResult>>("api/geocoding/search?q=" + Uri.EscapeDataString(q ?? ""));
        return r.Ok ? Json(r.Data) : BadRequest(new { message = r.Error });
    }

    // "Me too": open problems within 1 km of the chosen point.
    [HttpGet]
    public async Task<IActionResult> Nearby(decimal lat, decimal lon)
    {
        var r = await _api.GetAsync<List<ResQ.Application.DTOs.Community.NearbyIncident>>(FormattableString.Invariant($"api/incidents/nearby?latitude={lat}&longitude={lon}"));
        return Json(r.Ok ? r.Data : new List<ResQ.Application.DTOs.Community.NearbyIncident>());
    }

    // "Me too": I see this problem too.
    [HttpPost]
    public async Task<IActionResult> Confirm(int id)
    {
        var r = await _api.PostAsync<ResQ.Application.DTOs.Community.ConfirmResult>($"api/incidents/{id}/confirm", null);
        return r.Ok ? Json(r.Data) : BadRequest(new { message = Lang.T(r.Error) });
    }

    [HttpGet]
    public async Task<IActionResult> Reverse(decimal lat, decimal lon)
    {
        var r = await _api.GetAsync<Dictionary<string, string>>(FormattableString.Invariant($"api/geocoding/reverse?lat={lat}&lon={lon}"));
        return r.Ok ? Json(r.Data) : Json(new { address = (string?)null });
    }

    private async Task<ReportFormVm> WithCategories(ReportFormVm vm)
    {
        var c = await _api.GetAsync<List<CategoryResponse>>("api/categories");
        vm.Categories = c.Data?.Where(x => x.IsActive).ToList() ?? new();
        return vm;
    }
}
