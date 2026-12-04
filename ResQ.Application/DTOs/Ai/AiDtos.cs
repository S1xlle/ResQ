using System.ComponentModel.DataAnnotations;

namespace ResQ.Application.DTOs.Ai;

// Only the title and description are sent to the AI – never names, emails or phone numbers.
public record AiTextRequest(
    [Required, MinLength(3), MaxLength(150)] string Title,
    [Required, MinLength(5), MaxLength(2000)] string Description,
    int? IncidentId = null);     // optional: save the result for this incident

// POST /api/ai/analyze
public record AiAnalyzeRequest([Range(1, int.MaxValue)] int IncidentId);

// Source = "AI" (from the AI model) or "Fallback" (keyword rules, when the AI is unavailable).
public record ClassificationResult(string Category, decimal Confidence, string Reason, string Source);
public record PriorityResult(string Priority, string Explanation, string Source);
public record SummaryResult(string Summary, string Source);
public record DepartmentResult(string Department, string Reason, string Source);

public record FullAnalysisResult(
    int AnalysisId,
    int IncidentId,
    ClassificationResult Classification,
    PriorityResult Priority,
    SummaryResult Summary,
    DepartmentResult Department,
    string Note);

// One saved analysis (AIAnalyses table).
public record AiAnalysisResponse(int Id, int IncidentId, string? SuggestedCategory, string? SuggestedPriority,
    decimal? ConfidenceScore, string? Summary, string? DepartmentRecommendation, DateTime CreatedAt);

// POST /api/ai/photo ("Snap to report"): the AI looks at a photo and fills the report form.
// Available = false when the AI could not answer -> the citizen fills the form by hand.
// IsIncident = false when the photo does not show a problem.
public record PhotoAnalysisResult(bool Available, bool IsIncident, string? Title, string? Description,
    string? Category, string? Priority, string? SafetyTip, decimal Confidence);
