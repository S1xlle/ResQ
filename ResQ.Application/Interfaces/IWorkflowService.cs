using ResQ.Application.Common;
using ResQ.Application.DTOs.Assignments;
using ResQ.Application.DTOs.Incidents;

namespace ResQ.Application.Interfaces;

// The life of an incident: New -> Approved -> Assigned -> InProgress -> Resolved -> Closed (or Rejected).
// Every step is written in IncidentUpdates (history) and AuditLogs (who did it).
public interface IWorkflowService
{
    // Admin
    Task<ServiceResult<IncidentResponse>> ApproveAsync(int incidentId, string adminId, string? note);
    Task<ServiceResult<IncidentResponse>> RejectAsync(int incidentId, string adminId, string reason);
    Task<ServiceResult<IncidentResponse>> ChangePriorityAsync(int incidentId, string adminId, int priorityId);
    Task<ServiceResult<IncidentResponse>> ChangeCategoryAsync(int incidentId, string adminId, int categoryId);
    Task<ServiceResult<IncidentResponse>> CloseAsync(int incidentId, string adminId, string? note);
    Task<ServiceResult<AssignmentResponse>> AssignAsync(int incidentId, int teamId, string adminId);
    Task<IList<AssignmentResponse>> GetAllAssignmentsAsync(string? status);

    // Response team
    Task<IList<AssignmentResponse>> GetMyAssignmentsAsync(string userId);
    Task<ServiceResult<AssignmentResponse>> AcknowledgeAsync(int assignmentId, string userId);
    Task<ServiceResult<AssignmentResponse>> AddProgressAsync(int assignmentId, string userId, string note);
    Task<ServiceResult<AssignmentResponse>> CompleteAsync(int assignmentId, string userId, string note);
    Task<ServiceResult<int>> GetIncidentIdForMemberAsync(int assignmentId, string userId); // for completion photos
}
