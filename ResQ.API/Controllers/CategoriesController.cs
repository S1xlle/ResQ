using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ResQ.Application.DTOs.Categories;
using ResQ.Domain.Entities;
using ResQ.Infrastructure.Data;

namespace ResQ.API.Controllers;

// The door for incident categories (Fire, Flooding...).
// Read = everyone (even without login). Add / edit / deactivate = Admin only.
[ApiController]
[Route("api/categories")]
public class CategoriesController : ControllerBase
{
    private readonly ResQDbContext _db;
    private readonly ResQ.Application.Interfaces.IAuditService _audit;

    public CategoriesController(ResQDbContext db, ResQ.Application.Interfaces.IAuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    private string? CurrentUserId => User.FindFirst("sub")?.Value;

    // GET /api/categories – the list. Citizens see only active ones; the admin sees all.
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> GetAll()
    {
        var query = _db.Categories.AsQueryable();
        if (!User.IsInRole(Roles.Admin)) query = query.Where(c => c.IsActive);

        var list = await query.OrderBy(c => c.CategoryId)
            .Select(c => new CategoryResponse(c.CategoryId, c.CategoryName, c.Description, c.IsActive))
            .ToListAsync();
        return Ok(list); // 200
    }

    // GET /api/categories/{id} – one category.
    [HttpGet("{id:int}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetById(int id)
    {
        var c = await _db.Categories.FindAsync(id);
        if (c is null) return NotFound(); // 404
        return Ok(ToResponse(c));
    }

    // POST /api/categories – add a category (Admin).
    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Create(CategoryRequest request)
    {
        if (await _db.Categories.AnyAsync(c => c.CategoryName == request.Name))
            return Conflict(new { message = "This category already exists." }); // 409

        var c = new Category { CategoryName = request.Name, Description = request.Description, IsActive = request.IsActive };
        _db.Categories.Add(c);
        await _db.SaveChangesAsync();
        await _audit.LogAsync(CurrentUserId, "Created category " + c.CategoryName, "Category", c.CategoryId.ToString());
        return CreatedAtAction(nameof(GetById), new { id = c.CategoryId }, ToResponse(c)); // 201
    }

    // PUT /api/categories/{id} – edit a category (Admin).
    [HttpPut("{id:int}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Update(int id, CategoryRequest request)
    {
        var c = await _db.Categories.FindAsync(id);
        if (c is null) return NotFound();
        if (await _db.Categories.AnyAsync(x => x.CategoryName == request.Name && x.CategoryId != id))
            return Conflict(new { message = "This category already exists." });

        c.CategoryName = request.Name;
        c.Description = request.Description;
        c.IsActive = request.IsActive;
        await _db.SaveChangesAsync();
        await _audit.LogAsync(CurrentUserId, "Updated category", "Category", id.ToString());
        return Ok(ToResponse(c));
    }

    // DELETE /api/categories/{id} – deactivate (Admin).
    // We don't really delete it, because old incidents still use it. It just disappears from the citizen's list.
    [HttpDelete("{id:int}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Delete(int id)
    {
        var c = await _db.Categories.FindAsync(id);
        if (c is null) return NotFound();
        c.IsActive = false;
        await _db.SaveChangesAsync();
        await _audit.LogAsync(CurrentUserId, "Deactivated category", "Category", id.ToString());
        return NoContent(); // 204
    }

    private static CategoryResponse ToResponse(Category c) => new(c.CategoryId, c.CategoryName, c.Description, c.IsActive);
}
