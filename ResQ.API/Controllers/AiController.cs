using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ResQ.Application.Common;
using ResQ.Application.DTOs.Ai;
using ResQ.Application.Interfaces;
using ResQ.Infrastructure.Data;

namespace ResQ.API.Controllers;

// AI helpers. Only the title and description are sent to the AI (no personal data).
// Every answer is checked; if the AI is down, keyword rules answer instead (Source = "Fallback").
[ApiController]
[Route("api/ai")]
[Authorize]
public class AiController : ControllerBase
{
    private readonly IAiService _ai;
    private readonly IIncidentService _incidents;
    private readonly IAuditService _audit;

    public AiController(IAiService ai, IIncidentService incidents, IAuditService audit)
    {
        _ai = ai;
        _incidents = incidents;
        _audit = audit;
    }

    private string UserId => User.FindFirst("sub")!.Value;
    private bool IsStaff => User.IsInRole(Roles.Admin) || User.IsInRole(Roles.ResponseTeam);

    // POST /api/ai/classify – suggests a category (citizens use it as the "AI suggest" button).
    // If IncidentId is given (staff, or the owner), the result is saved in AIAnalyses.
    [HttpPost("classify")]
    public async Task<IActionResult> Classify(AiTextRequest request)
    {
        var result = await _ai.ClassifyAsync(request.Title, request.Description);
        if (request.IncidentId is int id && (await _incidents.GetByIdAsync(id, UserId, IsStaff)).Status == ResultStatus.Ok)
            await _ai.SaveClassificationAsync(id, result);
        return Ok(result);
    }

    // POST /api/ai/photo?lang=ar – "Snap to report": the AI reads the photo and fills the form.
    // The photo is only looked at, not saved (the citizen attaches it again when sending the report).
    [HttpPost("photo")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> Photo(IFormFile? file, [FromQuery] string? lang)
    {
        var types = new Dictionary<string, string> { [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".png"] = "image/png", [".webp"] = "image/webp" };
        if (file is null || file.Length == 0) return BadRequest(new { message = "Choose a photo." });
        if (file.Length > 5 * 1024 * 1024) return BadRequest(new { message = "The photo must be 5 MB or less." });
        if (!types.TryGetValue(Path.GetExtension(file.FileName).ToLowerInvariant(), out var mime))
            return BadRequest(new { message = "Only jpg, png or webp photos are allowed." });

        using var ms = new MemoryStream();
        await file.CopyToAsync(ms);
        return Ok(await _ai.AnalyzePhotoAsync(ms.ToArray(), mime, lang == "ar"));
    }

    // POST /api/ai/prioritize – Low / Medium / High / Critical + explanation.
    [HttpPost("prioritize")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Prioritize(AiTextRequest request) => Ok(await _ai.PrioritizeAsync(request.Title, request.Description));

    // POST /api/ai/summarize – one-sentence summary.
    [HttpPost("summarize")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Summarize(AiTextRequest request) => Ok(await _ai.SummarizeAsync(request.Title, request.Description));

    // POST /api/ai/department – which department should handle it.
    [HttpPost("department")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Department(AiTextRequest request) => Ok(await _ai.RecommendDepartmentAsync(request.Title, request.Description));

    // POST /api/ai/analyze – full analysis of a saved incident (also runs automatically after submission).
    [HttpPost("analyze")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Analyze(AiAnalyzeRequest request)
    {
        var result = await _ai.AnalyzeIncidentAsync(request.IncidentId);
        if (result.Status != ResultStatus.Ok) return NotFound(new { message = result.Message });
        await _audit.LogAsync(UserId, "Ran AI analysis", "Incident", request.IncidentId.ToString());
        return Ok(result.Data);
    }

    // GET /api/ai/duplicates/{incidentId} – possible duplicates (same category, 500 m, 48 h, similar text).
    // Only for the admin to review by hand – nothing is merged automatically.
    [HttpGet("duplicates/{incidentId:int}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Duplicates(int incidentId)
    {
        var result = await _incidents.FindDuplicatesAsync(incidentId);
        return result.Status == ResultStatus.Ok ? Ok(result.Data) : NotFound(new { message = result.Message });
    }

    // GET /api/ai/analysis/{incidentId} – saved AI results for an incident (staff).
    [HttpGet("analysis/{incidentId:int}")]
    [Authorize(Roles = Roles.Admin + "," + Roles.ResponseTeam)]
    public async Task<IActionResult> GetAnalysis(int incidentId) => Ok(await _ai.GetAnalysesAsync(incidentId));
}
