using System.ComponentModel.DataAnnotations;

namespace ResQ.Application.DTOs.Users;

// What the admin sees about each user (GET /api/users and GET /api/users/{id}).
public record UserResponse(
    string Id,
    string FullName,
    string Email,
    string? PhoneNumber,
    IList<string> Roles,
    bool IsActive,
    DateTime CreatedAt);

// PUT /api/users/{id} – the admin edits the user's details.
public record UpdateUserRequest(
    [Required, MaxLength(100)] string FullName,
    [Phone] string? PhoneNumber);

// PATCH /api/users/{id}/status – true = activate, false = deactivate (block).
public record UpdateStatusRequest(bool IsActive);
