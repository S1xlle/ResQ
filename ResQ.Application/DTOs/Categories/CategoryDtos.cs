using System.ComponentModel.DataAnnotations;

namespace ResQ.Application.DTOs.Categories;

// What everyone sees about a category (Fire, Flooding...).
public record CategoryResponse(int Id, string Name, string? Description, bool IsActive);

// POST / PUT /api/categories – the admin adds or edits a category.
public record CategoryRequest(
    [Required, MaxLength(100)] string Name,
    [MaxLength(300)] string? Description,
    bool IsActive = true);
