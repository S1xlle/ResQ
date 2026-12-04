using System.ComponentModel.DataAnnotations;

namespace ResQ.Application.DTOs.Auth;

// DTO = Data Transfer Object = the "form" the client sends or receives.

// POST /api/auth/register
public record RegisterRequest(
    [Required, MaxLength(100)] string FullName,
    [Required, EmailAddress] string Email,
    [Required, MinLength(8)] string Password);

// POST /api/auth/login
public record LoginRequest(
    [Required, EmailAddress] string Email,
    [Required] string Password);

// POST /api/auth/refresh-token and /api/auth/logout
public record RefreshTokenRequest(
    [Required] string RefreshToken);

// What login / refresh return: the 2 tickets.
public record AuthResponse(
    string AccessToken,        // short ticket (15 min) – used on every request
    DateTime AccessTokenExpiresAt,
    string RefreshToken,       // long ticket (7 days) – used only to get a new access token
    string FullName,
    string Email,
    IList<string> Roles);

// GET /api/auth/profile
public record ProfileResponse(
    string Id,
    string FullName,
    string Email,
    IList<string> Roles,
    bool IsActive,
    DateTime CreatedAt);

// PUT /api/auth/profile
public record UpdateProfileRequest([Required, MaxLength(100)] string FullName, [Phone, MaxLength(20)] string? PhoneNumber);

// POST /api/auth/change-password
public record ChangePasswordRequest([Required] string CurrentPassword, [Required, MinLength(8)] string NewPassword);
