using ResQ.Application.Common;
using ResQ.Application.DTOs.Audit;

namespace ResQ.Application.Interfaces;

// The security camera: writes down who did what, and when.
public interface IAuditService
{
    Task LogAsync(string? userId, string action, string entityName, string entityId);
    Task<PagedResult<AuditLogResponse>> GetAsync(AuditLogQuery query);
}
