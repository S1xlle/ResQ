using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ResQ.Application.DTOs.Notifications;
using ResQ.Web.Models;
using ResQ.Web.Services;

namespace ResQ.Web.Controllers;

public class HomeController : Controller
{
    private readonly ApiClient _api;
    public HomeController(ApiClient api) => _api = api;

    // Each role goes to its own home page.
    public IActionResult Index()
    {
        if (User.IsInRole("Admin")) return RedirectToAction("Index", "Admin");
        if (User.IsInRole("ResponseTeam")) return RedirectToAction("Index", "Team");
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Reports");
        return View();
    }

    // Live city pulse (JavaScript asks every 30 seconds). Works without login.
    [HttpGet]
    public async Task<IActionResult> Pulse()
    {
        var r = await _api.GetAsync<ResQ.Application.DTOs.Community.PulseResponse>("api/public/pulse");
        return r.Ok ? Json(r.Data) : StatusCode(503);
    }

    // The bell: my notifications (called by JavaScript in the layout).
    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Notifications()
    {
        var r = await _api.GetAsync<NotificationListResponse>("api/notifications");
        return r.Ok ? Json(r.Data) : Json(new NotificationListResponse(0, new List<NotificationResponse>()));
    }

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> ReadAllNotifications()
    {
        await _api.PatchAsync<object>("api/notifications/read-all", null);
        return Ok();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}
