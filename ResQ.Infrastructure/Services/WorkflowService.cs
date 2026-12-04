using Microsoft.EntityFrameworkCore;
using ResQ.Application.Common;
using ResQ.Application.DTOs.Assignments;
using ResQ.Application.DTOs.Incidents;
using ResQ.Application.Interfaces;
using ResQ.Domain.Entities;
using ResQ.Domain.Enums;
using ResQ.Infrastructure.Data;

namespace ResQ.Infrastructure.Services;

// The steps of an incident, with the rules for each step.
public class WorkflowService : IWorkflowService
{
    // Status ids (IncidentStatuses seed data).
    private const int New = 1, UnderReview = 2, Approved = 3, Rejected = 4, Assigned = 5, InProgress = 6, Resolved = 7, Closed = 8;

    private readonly ResQDbContext _db;
    private readonly IIncidentService _incidents;
    private readonly IAuditService _audit;

    public WorkflowService(ResQDbContext db, IIncidentService incidents, IAuditService audit)
    {
        _db = db;
        _incidents = incidents;
        _audit = audit;
    }

    // ---------------- Admin ----------------

    public Task<ServiceResult<IncidentResponse>> ApproveAsync(int incidentId, string adminId, string? note) =>
        MoveAsync(incidentId, adminId, Approved, new[] { New, UnderReview }, note ?? "Incident approved by the admin.", "Approved incident");

    public Task<ServiceResult<IncidentResponse>> RejectAsync(int incidentId, string adminId, string reason) =>
        MoveAsync(incidentId, adminId, Rejected, new[] { New, UnderReview }, "Rejected: " + reason, "Rejected incident");

    public Task<ServiceResult<IncidentResponse>> CloseAsync(int incidentId, string adminId, string? note) =>
        MoveAsync(incidentId, adminId, Closed, new[] { Resolved }, note ?? "Incident closed by the admin.", "Closed incident");

    public async Task<ServiceResult<IncidentResponse>> ChangePriorityAsync(int incidentId, string adminId, int priorityId)
    {
        var incident = await _db.Incidents.Include(i => i.Status).FirstOrDefaultAsync(i => i.IncidentId == incidentId);
        if (incident is null) return ServiceResult<IncidentResponse>.NotFound("Incident not found.");
        var priority = await _db.Priorities.FindAsync(priorityId);
        if (priority is null) return ServiceResult<IncidentResponse>.BadRequest("Unknown priority.");

        incident.PriorityId = priorityId;
        incident.UpdatedAt = DateTime.UtcNow;
        AddUpdate(incident, adminId, $"Priority set to {priority.PriorityName} by the admin.");
        await _db.SaveChangesAsync();
        await _audit.LogAsync(adminId, "Changed priority to " + priority.PriorityName, "Incident", incidentId.ToString());
        return await _incidents.GetByIdAsync(incidentId, adminId, true);
    }

    public async Task<ServiceResult<IncidentResponse>> ChangeCategoryAsync(int incidentId, string adminId, int categoryId)
    {
        var incident = await _db.Incidents.Include(i => i.Status).FirstOrDefaultAsync(i => i.IncidentId == incidentId);
        if (incident is null) return ServiceResult<IncidentResponse>.NotFound("Incident not found.");
        var category = await _db.Categories.FindAsync(categoryId);
        if (category is null) return ServiceResult<IncidentResponse>.BadRequest("Unknown category.");

        incident.CategoryId = categoryId;
        incident.UpdatedAt = DateTime.UtcNow;
        AddUpdate(incident, adminId, $"Category set to {category.CategoryName} by the admin.");
        await _db.SaveChangesAsync();
        await _audit.LogAsync(adminId, "Changed category to " + category.CategoryName, "Incident", incidentId.ToString());
        return await _incidents.GetByIdAsync(incidentId, adminId, true);
    }

    public async Task<ServiceResult<AssignmentResponse>> AssignAsync(int incidentId, int teamId, string adminId)
    {
        var incident = await _db.Incidents.Include(i => i.Status).FirstOrDefaultAsync(i => i.IncidentId == incidentId);
        if (incident is null) return ServiceResult<AssignmentResponse>.NotFound("Incident not found.");
        if (incident.StatusId != Approved)
            return ServiceResult<AssignmentResponse>.BadRequest($"Only approved incidents can be assigned (status is {incident.Status!.StatusName}).");

        var team = await _db.ResponseTeams.Include(t => t.Members).FirstOrDefaultAsync(t => t.TeamId == teamId);
        if (team is null) return ServiceResult<AssignmentResponse>.NotFound("Team not found.");
        if (!team.IsAvailable) return ServiceResult<AssignmentResponse>.BadRequest("This team is not available.");
        if (team.Members.Count == 0) return ServiceResult<AssignmentResponse>.BadRequest("This team has no members.");

        var assignment = new IncidentAssignment { IncidentId = incidentId, TeamId = teamId, AssignedByUserId = adminId };
        _db.IncidentAssignments.Add(assignment);
        incident.StatusId = Assigned;
        incident.UpdatedAt = DateTime.UtcNow;
        team.IsAvailable = false; // busy until the work is completed
        AddUpdate(incident, adminId, $"Assigned to team {team.TeamName}.", "Assigned");
        await _db.SaveChangesAsync();
        await _audit.LogAsync(adminId, $"Assigned incident to team {team.TeamName}", "Incident", incidentId.ToString());
        return ServiceResult<AssignmentResponse>.Ok(await LoadAsync(assignment.AssignmentId));
    }

    public async Task<IList<AssignmentResponse>> GetAllAssignmentsAsync(string? status)
    {
        var query = Assignments.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<AssignmentStatus>(status, true, out var s))
            query = query.Where(a => a.AssignmentStatus == s);
        return (await query.OrderByDescending(a => a.AssignedAt).ToListAsync()).Select(ToResponse).ToList();
    }

    // ---------------- Response team ----------------

    public async Task<IList<AssignmentResponse>> GetMyAssignmentsAsync(string userId) =>
        (await Assignments.AsNoTracking()
            .Where(a => a.Team!.Members.Any(m => m.UserId == userId))
            .OrderByDescending(a => a.AssignedAt).ToListAsync()).Select(ToResponse).ToList();

    public async Task<ServiceResult<AssignmentResponse>> AcknowledgeAsync(int assignmentId, string userId)
    {
        var (a, error) = await ForMemberAsync(assignmentId, userId);
        if (error is not null) return error;
        if (a!.AssignmentStatus != AssignmentStatus.Assigned)
            return ServiceResult<AssignmentResponse>.BadRequest($"Already {a.AssignmentStatus}.");

        a.AssignmentStatus = AssignmentStatus.Acknowledged;
        AddUpdate(a.Incident!, userId, $"Team {a.Team!.TeamName} acknowledged the assignment.", "Assigned");
        await _db.SaveChangesAsync();
        await _audit.LogAsync(userId, "Acknowledged assignment", "IncidentAssignment", assignmentId.ToString());
        return ServiceResult<AssignmentResponse>.Ok(await LoadAsync(assignmentId));
    }

    public async Task<ServiceResult<AssignmentResponse>> AddProgressAsync(int assignmentId, string userId, string note)
    {
        var (a, error) = await ForMemberAsync(assignmentId, userId);
        if (error is not null) return error;
        if (a!.AssignmentStatus == AssignmentStatus.Assigned)
            return ServiceResult<AssignmentResponse>.BadRequest("Acknowledge the assignment first.");
        if (a.AssignmentStatus == AssignmentStatus.Completed)
            return ServiceResult<AssignmentResponse>.BadRequest("This assignment is already completed.");

        a.AssignmentStatus = AssignmentStatus.InProgress;
        a.Incident!.RespondedAt ??= DateTime.UtcNow; // response time is measured until the work starts
        a.Incident!.StatusId = InProgress; // the work has started
        a.Incident.UpdatedAt = DateTime.UtcNow;
        AddUpdate(a.Incident, userId, "Progress: " + note, "InProgress");
        await _db.SaveChangesAsync();
        await _audit.LogAsync(userId, "Added progress note", "IncidentAssignment", assignmentId.ToString());
        return ServiceResult<AssignmentResponse>.Ok(await LoadAsync(assignmentId));
    }

    public async Task<ServiceResult<AssignmentResponse>> CompleteAsync(int assignmentId, string userId, string note)
    {
        var (a, error) = await ForMemberAsync(assignmentId, userId);
        if (error is not null) return error;
        if (a!.AssignmentStatus != AssignmentStatus.InProgress)
            return ServiceResult<AssignmentResponse>.BadRequest("Only work in progress can be completed (add a progress note first).");

        a.AssignmentStatus = AssignmentStatus.Completed;
        a.Incident!.StatusId = Resolved;
        a.Incident.UpdatedAt = DateTime.UtcNow;
        a.Team!.IsAvailable = true; // free for the next incident
        AddUpdate(a.Incident, userId, "Completed: " + note, "Resolved");
        await _db.SaveChangesAsync();
        await _audit.LogAsync(userId, "Completed assignment", "IncidentAssignment", assignmentId.ToString());
        return ServiceResult<AssignmentResponse>.Ok(await LoadAsync(assignmentId));
    }

    public async Task<ServiceResult<int>> GetIncidentIdForMemberAsync(int assignmentId, string userId)
    {
        var (a, error) = await ForMemberAsync(assignmentId, userId);
        if (error is not null) return error.Status == ResultStatus.NotFound ? ServiceResult<int>.NotFound(error.Message!) : ServiceResult<int>.Forbidden(error.Message!);
        return ServiceResult<int>.Ok(a!.IncidentId);
    }

    // ---------------- helpers ----------------

    private IQueryable<IncidentAssignment> Assignments => _db.IncidentAssignments
        .Include(a => a.Incident).ThenInclude(i => i!.Status)
        .Include(a => a.Incident).ThenInclude(i => i!.Priority)
        .Include(a => a.Incident).ThenInclude(i => i!.Category)
        .Include(a => a.Team)
        .Include(a => a.AssignedByUser);

    private async Task<AssignmentResponse> LoadAsync(int id) => ToResponse(await Assignments.AsNoTracking().FirstAsync(a => a.AssignmentId == id));

    // The assignment, only if the user is a member of its team.
    private async Task<(IncidentAssignment?, ServiceResult<AssignmentResponse>?)> ForMemberAsync(int assignmentId, string userId)
    {
        var a = await _db.IncidentAssignments.Include(x => x.Incident).Include(x => x.Team).ThenInclude(t => t!.Members)
            .FirstOrDefaultAsync(x => x.AssignmentId == assignmentId);
        if (a is null) return (null, ServiceResult<AssignmentResponse>.NotFound("Assignment not found."));
        if (!a.Team!.Members.Any(m => m.UserId == userId))
            return (null, ServiceResult<AssignmentResponse>.Forbidden("You are not a member of this team."));
        return (a, null);
    }

    private async Task<ServiceResult<IncidentResponse>> MoveAsync(int incidentId, string adminId, int toStatus, int[] allowedFrom, string note, string auditAction)
    {
        var incident = await _db.Incidents.Include(i => i.Status).FirstOrDefaultAsync(i => i.IncidentId == incidentId);
        if (incident is null) return ServiceResult<IncidentResponse>.NotFound("Incident not found.");
        if (!allowedFrom.Contains(incident.StatusId))
            return ServiceResult<IncidentResponse>.BadRequest($"Not possible when the status is {incident.Status!.StatusName}.");

        var target = await _db.IncidentStatuses.FindAsync(toStatus);
        incident.StatusId = toStatus;
        incident.UpdatedAt = DateTime.UtcNow;
        AddUpdate(incident, adminId, note, target!.StatusName);
        await _db.SaveChangesAsync();
        await _audit.LogAsync(adminId, auditAction, "Incident", incidentId.ToString());
        return await _incidents.GetByIdAsync(incidentId, adminId, true);
    }

    private void AddUpdate(Incident incident, string userId, string description, string? status = null) =>
        _db.IncidentUpdates.Add(new IncidentUpdate
        {
            IncidentId = incident.IncidentId,
            UpdatedByUserId = userId,
            Status = status ?? incident.Status?.StatusName ?? "",
            Description = description.Length > 1000 ? description[..1000] : description
        });

    private static AssignmentResponse ToResponse(IncidentAssignment a) => new(
        a.AssignmentId, a.IncidentId, a.Incident!.ReferenceNumber, a.Incident.Title, a.Incident.Status?.StatusName ?? "",
        a.Incident.Priority?.PriorityName, a.Incident.Category?.CategoryName ?? "", a.Incident.Latitude, a.Incident.Longitude, a.Incident.Address,
        a.TeamId, a.Team?.TeamName ?? "", a.AssignmentStatus.ToString(), a.AssignedByUser?.FullName ?? "", a.AssignedAt);
}
