using Microsoft.EntityFrameworkCore;
using ResQ.Application.Common;
using ResQ.Application.DTOs.Audit;
using ResQ.Application.Interfaces;
using ResQ.Domain.Entities;
using ResQ.Infrastructure.Data;

namespace ResQ.Infrastructure.Services;

public class AuditService : IAuditService
{
    private readonly ResQDbContext _db;
    public AuditService(ResQDbContext db) => _db = db;

    public async Task LogAsync(string? userId, string action, string entityName, string entityId)
    {
        _db.AuditLogs.Add(new AuditLog
        {
            UserId = string.IsNullOrEmpty(userId) ? null : userId,
            Action = action.Length > 100 ? action[..100] : action,
            EntityName = entityName,
            EntityId = entityId
        });
        await _db.SaveChangesAsync();
    }

    public async Task<PagedResult<AuditLogResponse>> GetAsync(AuditLogQuery q)
    {
        var query = _db.AuditLogs.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q.UserId)) query = query.Where(a => a.UserId == q.UserId);
        if (!string.IsNullOrWhiteSpace(q.Action)) query = query.Where(a => a.Action.Contains(q.Action));
        if (!string.IsNullOrWhiteSpace(q.EntityName)) query = query.Where(a => a.EntityName == q.EntityName);

        var total = await query.CountAsync();
        var items = await query.OrderByDescending(a => a.CreatedAt)
            .Skip((q.Page - 1) * q.PageSize).Take(q.PageSize)
            .Select(a => new AuditLogResponse(a.AuditId, a.UserId, a.User != null ? a.User.FullName : null, a.Action, a.EntityName, a.EntityId, a.CreatedAt))
            .ToListAsync();
        return new PagedResult<AuditLogResponse>(items, q.Page, q.PageSize, total);
    }
}
