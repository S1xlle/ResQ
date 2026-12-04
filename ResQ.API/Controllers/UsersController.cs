using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ResQ.Application.DTOs.Users;
using ResQ.Domain.Entities;
using ResQ.Infrastructure.Data;

namespace ResQ.API.Controllers;

// The admin's office: see, edit and block users. All routes start with /api/users
// The guard: ONLY Admin can enter. No token -> 401, wrong role -> 403.
[ApiController]
[Route("api/users")]
[Authorize(Roles = Roles.Admin)]
public class UsersController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly ResQDbContext _db;
    private readonly ResQ.Application.Interfaces.IAuditService _audit;

    public UsersController(UserManager<ApplicationUser> users, ResQDbContext db, ResQ.Application.Interfaces.IAuditService audit)
    {
        _users = users;
        _db = db;
        _audit = audit;
    }

    // 1) GET /api/users – list all users.
    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var list = await _users.Users.OrderBy(u => u.CreatedAt).ToListAsync();
        var result = new List<UserResponse>();
        foreach (var u in list)
            result.Add(await ToResponse(u));
        return Ok(result); // 200
    }

    // 2) GET /api/users/{id} – one user.
    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(string id)
    {
        var user = await _users.FindByIdAsync(id);
        if (user is null) return NotFound(); // 404
        return Ok(await ToResponse(user));
    }

    // 3) PUT /api/users/{id} – edit name and phone.
    [HttpPut("{id}")]
    public async Task<IActionResult> Update(string id, UpdateUserRequest request)
    {
        var user = await _users.FindByIdAsync(id);
        if (user is null) return NotFound();

        user.FullName = request.FullName;
        user.PhoneNumber = request.PhoneNumber;
        var result = await _users.UpdateAsync(user);
        if (!result.Succeeded)
            return BadRequest(new { errors = result.Errors.Select(e => e.Description) }); // 400

        await _audit.LogAsync(User.FindFirst("sub")?.Value, "Edited user", "User", user.Id);
        return Ok(await ToResponse(user));
    }

    // 4) PATCH /api/users/{id}/status – activate or deactivate (block) a user.
    [HttpPatch("{id}/status")]
    public async Task<IActionResult> UpdateStatus(string id, UpdateStatusRequest request)
    {
        var user = await _users.FindByIdAsync(id);
        if (user is null) return NotFound();

        // The admin must not block themselves by mistake.
        if (user.Id == User.FindFirst("sub")?.Value && !request.IsActive)
            return BadRequest(new { message = "You cannot deactivate your own account." });

        user.IsActive = request.IsActive;
        await _users.UpdateAsync(user);

        // Blocked -> cancel all their refresh tokens, so they are logged out everywhere.
        if (!request.IsActive)
        {
            var tokens = await _db.RefreshTokens
                .Where(t => t.UserId == user.Id && t.RevokedAt == null).ToListAsync();
            tokens.ForEach(t => t.RevokedAt = DateTime.UtcNow);
            await _db.SaveChangesAsync();
        }

        await _audit.LogAsync(User.FindFirst("sub")?.Value, request.IsActive ? "Activated user" : "Deactivated user", "User", user.Id);
        return Ok(await ToResponse(user));
    }

    private async Task<UserResponse> ToResponse(ApplicationUser u) =>
        new(u.Id, u.FullName, u.Email!, u.PhoneNumber, await _users.GetRolesAsync(u), u.IsActive, u.CreatedAt);
}
