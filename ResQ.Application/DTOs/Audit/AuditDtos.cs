using System.ComponentModel.DataAnnotations;

namespace ResQ.Application.DTOs.Audit;

public record AuditLogResponse(int Id, string? UserId, string? UserName, string Action, string EntityName, string EntityId, DateTime CreatedAt);

// GET /api/audit-logs?userId=&action=&entityName=&page=&pageSize=
public class AuditLogQuery
{
    public string? UserId { get; set; }
    [MaxLength(100)] public string? Action { get; set; }
    [MaxLength(100)] public string? EntityName { get; set; }
    [Range(1, int.MaxValue)] public int Page { get; set; } = 1;
    [Range(1, 100)] public int PageSize { get; set; } = 20;
}
