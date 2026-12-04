using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ResQ.Application.Common;
using ResQ.Application.DTOs.Ai;
using ResQ.Application.Interfaces;
using ResQ.Domain.Entities;
using ResQ.Infrastructure.Data;

namespace ResQ.Infrastructure.Ai;

// Uses the AI (Gemini) and checks every answer before trusting it.
// If the AI is down or answers something strange -> keyword fallback. The incident is never lost.
public class AiService : IAiService
{
    private static readonly string[] Priorities = { "Low", "Medium", "High", "Critical" };
    private const string Note = "AI results are suggestions only. Confidence is an estimate, not a guarantee – the admin reviews and can override them.";

    private readonly GeminiClient _ai;
    private readonly ResQDbContext _db;

    public AiService(GeminiClient ai, ResQDbContext db)
    {
        _ai = ai;
        _db = db;
    }

    private async Task<List<string>> CategoryNamesAsync() =>
        await _db.Categories.Where(c => c.IsActive).Select(c => c.CategoryName).ToListAsync();

    // Only the title and the description go to the AI (no personal data).
    private static string Report(string title, string description) =>
        $"Title: {title.Trim()}\nDescription: {description.Trim()}";

    public async Task<ClassificationResult> ClassifyAsync(string title, string description)
    {
        var categories = await CategoryNamesAsync();
        var prompt = $$"""
            You classify community incident reports for a city emergency platform.
            Choose exactly ONE category from this list: {{string.Join(", ", categories)}}.
            Reply with JSON only, no other text: {"category":"<one of the list>","confidence":<number 0 to 1>,"reason":"<one short sentence>"}

            {{Report(title, description)}}
            """;

        var json = await _ai.AskJsonAsync(prompt);
        if (json is { } j && TryGetString(j, "category", out var category))
        {
            // Validate against the categories we really have. Unknown -> Other.
            var match = categories.FirstOrDefault(c => c.Equals(category.Trim(), StringComparison.OrdinalIgnoreCase)) ?? "Other";
            var confidence = TryGetDecimal(j, "confidence");
            var reason = TryGetString(j, "reason", out var r) ? Cut(r, 300) : "";
            if (match == "Other" && !category.Trim().Equals("Other", StringComparison.OrdinalIgnoreCase))
                reason = $"The AI answered \"{Cut(category, 50)}\", which is not a known category, so it was set to Other. " + reason;
            return new ClassificationResult(match, confidence, reason, "AI");
        }

        var fb = KeywordFallback.Classify(title + " " + description, categories);
        return new ClassificationResult(fb.Category, fb.Confidence, fb.Reason, "Fallback");
    }

    public async Task<PriorityResult> PrioritizeAsync(string title, string description)
    {
        var prompt = $$"""
            You set the priority of a community incident report for a city emergency platform.
            Critical = people's lives in danger now. High = serious hazard. Medium = needs action soon. Low = minor issue.
            Reply with JSON only: {"priority":"Low|Medium|High|Critical","explanation":"<one short sentence>"}

            {{Report(title, description)}}
            """;
        var json = await _ai.AskJsonAsync(prompt);
        if (json is { } j && TryGetString(j, "priority", out var p))
        {
            var match = Priorities.FirstOrDefault(x => x.Equals(p.Trim(), StringComparison.OrdinalIgnoreCase));
            if (match is not null)
                return new PriorityResult(match, TryGetString(j, "explanation", out var e) ? Cut(e, 300) : "", "AI");
        }
        var fb = KeywordFallback.Prioritize(title + " " + description);
        return new PriorityResult(fb.Priority, fb.Explanation, "Fallback");
    }

    public async Task<SummaryResult> SummarizeAsync(string title, string description)
    {
        var prompt = $$"""
            Summarize this community incident report in one clear sentence (max 30 words) for a city administrator.
            Reply with JSON only: {"summary":"<the sentence>"}

            {{Report(title, description)}}
            """;
        var json = await _ai.AskJsonAsync(prompt);
        if (json is { } j && TryGetString(j, "summary", out var s) && !string.IsNullOrWhiteSpace(s))
            return new SummaryResult(Cut(s, 500), "AI");
        return new SummaryResult(KeywordFallback.Summarize(title, description), "Fallback");
    }

    public async Task<DepartmentResult> RecommendDepartmentAsync(string title, string description)
    {
        var prompt = $$"""
            Which city department should handle this incident? Choose ONE from: {{string.Join(", ", KeywordFallback.Departments)}}.
            Reply with JSON only: {"department":"<one of the list>","reason":"<one short sentence>"}

            {{Report(title, description)}}
            """;
        var json = await _ai.AskJsonAsync(prompt);
        if (json is { } j && TryGetString(j, "department", out var d))
        {
            var match = KeywordFallback.Departments.FirstOrDefault(x => x.Equals(d.Trim(), StringComparison.OrdinalIgnoreCase));
            if (match is not null)
                return new DepartmentResult(match, TryGetString(j, "reason", out var r) ? Cut(r, 300) : "", "AI");
        }
        var category = KeywordFallback.Classify(title + " " + description, await CategoryNamesAsync()).Category;
        return new DepartmentResult(KeywordFallback.DepartmentFor(category), $"Keyword rule: usual department for {category}.", "Fallback");
    }

    public async Task<ServiceResult<FullAnalysisResult>> AnalyzeIncidentAsync(int incidentId)
    {
        var incident = await _db.Incidents.FindAsync(incidentId);
        if (incident is null) return ServiceResult<FullAnalysisResult>.NotFound("Incident not found.");

        var (classification, priority, summary, department) = await AnalyzeTextAsync(incident.Title, incident.Description);

        var analysis = new AIAnalysis
        {
            IncidentId = incidentId,
            SuggestedCategory = classification.Category,
            SuggestedPriority = priority.Priority,
            ConfidenceScore = classification.Confidence,
            Summary = Cut(summary.Summary, 500),
            DepartmentRecommendation = department.Department
        };
        _db.AIAnalyses.Add(analysis);

        // First priority comes from the AI suggestion; the admin can change it at any time.
        // The AI call takes a few seconds, so read the incident again: if the admin set a priority meanwhile, keep it.
        var suggestedId = await _db.Priorities.Where(p => p.PriorityName == priority.Priority).Select(p => (int?)p.PriorityId).FirstOrDefaultAsync();
        await _db.SaveChangesAsync(); // saves the analysis
        if (suggestedId is not null)
        {
            if (_db.Database.IsRelational())
                // One SQL statement: set the priority ONLY if it is still empty, so an admin's choice is never overwritten.
                await _db.Incidents.Where(i => i.IncidentId == incidentId && i.PriorityId == null)
                    .ExecuteUpdateAsync(u => u.SetProperty(i => i.PriorityId, suggestedId));
            else
            {
                await _db.Entry(incident).ReloadAsync();
                if (incident.PriorityId is null) { incident.PriorityId = suggestedId; await _db.SaveChangesAsync(); }
            }
        }
        return ServiceResult<FullAnalysisResult>.Ok(new FullAnalysisResult(analysis.AnalysisId, incidentId, classification, priority, summary, department, Note));
    }

    // ONE AI call that returns everything (faster than 4 calls). Each part is checked on its own;
    // a missing or wrong part falls back to the keyword rules.
    private async Task<(ClassificationResult, PriorityResult, SummaryResult, DepartmentResult)> AnalyzeTextAsync(string title, string description)
    {
        var categories = await CategoryNamesAsync();
        var prompt = $$"""
            You analyze community incident reports for a city emergency platform.
            category: exactly ONE of: {{string.Join(", ", categories)}}
            priority: Critical = lives in danger now, High = serious hazard, Medium = needs action soon, Low = minor issue.
            department: exactly ONE of: {{string.Join(", ", KeywordFallback.Departments)}}
            summary: one clear sentence, max 30 words.
            Reply with JSON only:
            {"category":"","confidence":0.0,"reason":"","priority":"","priorityExplanation":"","summary":"","department":"","departmentReason":""}

            {{Report(title, description)}}
            """;
        var json = await _ai.AskJsonAsync(prompt);
        var text = title + " " + description;

        ClassificationResult c;
        if (json is { } j1 && TryGetString(j1, "category", out var cat))
        {
            var match = categories.FirstOrDefault(x => x.Equals(cat.Trim(), StringComparison.OrdinalIgnoreCase)) ?? "Other";
            c = new ClassificationResult(match, TryGetDecimal(j1, "confidence"), TryGetString(j1, "reason", out var r) ? Cut(r, 300) : "", "AI");
        }
        else { var f = KeywordFallback.Classify(text, categories); c = new ClassificationResult(f.Category, f.Confidence, f.Reason, "Fallback"); }

        PriorityResult p;
        if (json is { } j2 && TryGetString(j2, "priority", out var pr) && Priorities.FirstOrDefault(x => x.Equals(pr.Trim(), StringComparison.OrdinalIgnoreCase)) is { } pm)
            p = new PriorityResult(pm, TryGetString(j2, "priorityExplanation", out var e) ? Cut(e, 300) : "", "AI");
        else { var f = KeywordFallback.Prioritize(text); p = new PriorityResult(f.Priority, f.Explanation, "Fallback"); }

        SummaryResult s = json is { } j3 && TryGetString(j3, "summary", out var sm)
            ? new SummaryResult(Cut(sm, 500), "AI")
            : new SummaryResult(KeywordFallback.Summarize(title, description), "Fallback");

        DepartmentResult d;
        if (json is { } j4 && TryGetString(j4, "department", out var dep) && KeywordFallback.Departments.FirstOrDefault(x => x.Equals(dep.Trim(), StringComparison.OrdinalIgnoreCase)) is { } dm)
            d = new DepartmentResult(dm, TryGetString(j4, "departmentReason", out var dr) ? Cut(dr, 300) : "", "AI");
        else d = new DepartmentResult(KeywordFallback.DepartmentFor(c.Category), $"Keyword rule: usual department for {c.Category}.", "Fallback");

        return (c, p, s, d);
    }

    public async Task SaveClassificationAsync(int incidentId, ClassificationResult result)
    {
        if (!await _db.Incidents.AnyAsync(i => i.IncidentId == incidentId)) return;
        _db.AIAnalyses.Add(new AIAnalysis { IncidentId = incidentId, SuggestedCategory = result.Category, ConfidenceScore = result.Confidence });
        await _db.SaveChangesAsync();
    }

    public async Task<IList<AiAnalysisResponse>> GetAnalysesAsync(int incidentId) =>
        await _db.AIAnalyses.AsNoTracking().Where(a => a.IncidentId == incidentId).OrderByDescending(a => a.CreatedAt)
            .Select(a => new AiAnalysisResponse(a.AnalysisId, a.IncidentId, a.SuggestedCategory, a.SuggestedPriority, a.ConfidenceScore, a.Summary, a.DepartmentRecommendation, a.CreatedAt))
            .ToListAsync();

    // ---------- helpers: never trust the AI's JSON blindly ----------
    private static bool TryGetString(JsonElement j, string name, out string value)
    {
        value = "";
        if (j.ValueKind != JsonValueKind.Object || !j.TryGetProperty(name, out var p) || p.ValueKind != JsonValueKind.String) return false;
        value = p.GetString() ?? "";
        return value.Length > 0;
    }

    private static decimal TryGetDecimal(JsonElement j, string name)
    {
        if (j.ValueKind == JsonValueKind.Object && j.TryGetProperty(name, out var p))
        {
            decimal v = p.ValueKind switch
            {
                JsonValueKind.Number when p.TryGetDecimal(out var d) => d,
                JsonValueKind.String when decimal.TryParse(p.GetString(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var d) => d,
                _ => 0.5m
            };
            if (v > 1 && v <= 100) v /= 100; // "85" -> 0.85
            return Math.Round(Math.Clamp(v, 0, 1), 2);
        }
        return 0.5m;
    }

    private static string Cut(string s, int max) => s.Length <= max ? s : s[..max];

    // "Snap to report": the AI looks at the photo and fills the form. Nothing is saved here;
    // the citizen checks and changes the answer before sending. If the AI is down, Available = false.
    public async Task<PhotoAnalysisResult> AnalyzePhotoAsync(byte[] image, string mimeType, bool arabic)
    {
        var none = new PhotoAnalysisResult(false, false, null, null, null, null, null, 0);
        var categories = await CategoryNamesAsync();
        var language = arabic ? "Arabic" : "English";
        var prompt = $$"""
            You help a citizen report a community problem to a city emergency platform, from one photo.
            Look at the photo. Is there a real community problem in it (road damage, fire, smoke, flooding, broken cable,
            damaged building, garbage, danger to people...)? If the photo shows no problem (a selfie, a document, a normal street), set isIncident to false.
            Choose the category ONLY from this list: {{string.Join(", ", categories)}}.
            Priority is one of: Low, Medium, High, Critical (Critical = danger to life now, like fire or a live cable).
            Write "title", "description" and "safetyTip" in {{language}}. Describe only what you see; do not invent places or names.
            Reply with JSON only:
            {"isIncident":true,"title":"<max 8 words>","description":"<2 short sentences>","category":"<one of the list>","priority":"<Low|Medium|High|Critical>","safetyTip":"<one short sentence for the citizen>","confidence":<0 to 1>}
            """;
        var json = await _ai.AskJsonWithImageAsync(prompt, image, mimeType);
        if (json is not { ValueKind: JsonValueKind.Object } o) return none;

        string? Text(string name, int max)
        {
            if (!o.TryGetProperty(name, out var v) || v.ValueKind != JsonValueKind.String) return null;
            var t = v.GetString()!.Trim();
            return t.Length == 0 ? null : t.Length > max ? t[..max] : t;
        }
        var isIncident = o.TryGetProperty("isIncident", out var inc) && inc.ValueKind == JsonValueKind.True;
        // Never trust the AI blindly: the category and priority must be real values.
        var category = categories.FirstOrDefault(c => c.Equals(Text("category", 80), StringComparison.OrdinalIgnoreCase));
        var priority = new[] { "Low", "Medium", "High", "Critical" }.FirstOrDefault(p => p.Equals(Text("priority", 20), StringComparison.OrdinalIgnoreCase));
        var confidence = o.TryGetProperty("confidence", out var c) && c.TryGetDecimal(out var d) ? Math.Clamp(d, 0, 1) : 0.5m;
        return new PhotoAnalysisResult(true, isIncident, Text("title", 150), Text("description", 1000), category, priority, Text("safetyTip", 300), confidence);
    }
}
