using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ResQ.Application.DTOs.Audit;
using ResQ.Application.Interfaces;
using ResQ.Infrastructure.Data;

namespace ResQ.API.Controllers;

// GET /api/audit-logs – who did what and when (Admin only).
[ApiController]
[Route("api/audit-logs")]
[Authorize(Roles = Roles.Admin)]
public class AuditLogsController : ControllerBase
{
    private readonly IAuditService _audit;
    public AuditLogsController(IAuditService audit) => _audit = audit;

    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] AuditLogQuery query) => Ok(await _audit.GetAsync(query));
}
