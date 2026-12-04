namespace ResQ.Domain.Entities;

// AIAnalyses table – what the AI suggested for an incident (the admin reviews it).
public class AIAnalysis
{
    // PK.
    public int AnalysisId { get; set; }

    // FK -> Incidents.
    public int IncidentId { get; set; }
    public Incident? Incident { get; set; }

    // AI suggestions.
    public string? SuggestedCategory { get; set; }
    public string? SuggestedPriority { get; set; }

    // 0–100. Only a hint, not a guarantee.
    public decimal? ConfidenceScore { get; set; }

    // Short summary of the description.
    public string? Summary { get; set; }

    // Suggested department, e.g. "Road Maintenance Department".
    public string? DepartmentRecommendation { get; set; }

    // When the analysis was made.
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
