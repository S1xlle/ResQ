using ResQ.Application.Common;
using ResQ.Application.DTOs.Ai;

namespace ResQ.Application.Interfaces;

// The AI helper. Every method works even when the AI is down (keyword fallback).
// The results are SUGGESTIONS – the admin can always override them.
public interface IAiService
{
    Task<ClassificationResult> ClassifyAsync(string title, string description);
    Task<PriorityResult> PrioritizeAsync(string title, string description);
    Task<SummaryResult> SummarizeAsync(string title, string description);
    Task<DepartmentResult> RecommendDepartmentAsync(string title, string description);

    // Runs everything for one incident and saves it in AIAnalyses.
    Task<ServiceResult<FullAnalysisResult>> AnalyzeIncidentAsync(int incidentId);
    Task<IList<AiAnalysisResponse>> GetAnalysesAsync(int incidentId);
    Task SaveClassificationAsync(int incidentId, ClassificationResult result);

    // "Snap to report": reads one photo and suggests the title, description, type and priority.
    Task<PhotoAnalysisResult> AnalyzePhotoAsync(byte[] image, string mimeType, bool arabic);
}

// Incidents waiting for automatic AI analysis (runs in the background after submission).
public interface IAnalysisQueue
{
    void Enqueue(int incidentId);
}
