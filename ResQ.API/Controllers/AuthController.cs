using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using ResQ.Application.DTOs.Auth;
using ResQ.Application.Interfaces;
using ResQ.Domain.Entities;
using ResQ.Infrastructure.Data;

namespace ResQ.API.Controllers;

// The "reception desk" for login and logout. All routes start with /api/auth
[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly ITokenService _tokens;
    private readonly IIncidentEvents _events;

    public AuthController(UserManager<ApplicationUser> users, ITokenService tokens, IIncidentEvents events)
    {
        _users = users;
        _tokens = tokens;
        _events = events;
    }

    // 1) REGISTER – a citizen creates a new account.
    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest request)
    {
        if (await _users.FindByEmailAsync(request.Email) is not null)
            return Conflict(new { message = "This email is already registered." }); // 409

        var user = new ApplicationUser { UserName = request.Email, Email = request.Email, FullName = request.FullName };
        var result = await _users.CreateAsync(user, request.Password); // the password is hashed by Identity
        if (!result.Succeeded)
            return BadRequest(new { errors = result.Errors.Select(e => e.Description) }); // 400

        await _users.AddToRoleAsync(user, Roles.Citizen); // everyone who registers is a Citizen
        await _events.UserRegisteredAsync(user.Id);       // welcome email (never blocks)
        return Ok(await BuildAuthResponse(user)); // 200 + tokens (logged in directly)
    }

    // 2) LOGIN – email + password -> 2 tokens.
    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var user = await _users.FindByEmailAsync(request.Email);
        if (user is null || !await _users.CheckPasswordAsync(user, request.Password))
            return Unauthorized(new { message = "Wrong email or password." }); // 401

        if (!user.IsActive)
            return Unauthorized(new { message = "This account is deactivated." }); // 401

        return Ok(await BuildAuthResponse(user));
    }

    // 3) REFRESH TOKEN – old refresh token -> new pair of tokens (no password needed).
    [HttpPost("refresh-token")]
    public async Task<IActionResult> RefreshToken(RefreshTokenRequest request)
    {
        var user = await _tokens.UseRefreshTokenAsync(request.RefreshToken);
        if (user is null || !user.IsActive)
            return Unauthorized(new { message = "Invalid or expired refresh token." }); // 401

        return Ok(await BuildAuthResponse(user));
    }

    // 4) LOGOUT – cancels the refresh token (sets RevokedAt).
    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(RefreshTokenRequest request)
    {
        var userId = User.FindFirst("sub")!.Value;
        if (!await _tokens.RevokeRefreshTokenAsync(request.RefreshToken, userId))
            return BadRequest(new { message = "Token not found or already revoked." });

        return NoContent(); // 204 = done, nothing to return
    }

    // 5) PROFILE – who am I? Needs a valid access token.
    [Authorize]
    [HttpGet("profile")]
    public async Task<IActionResult> Profile()
    {
        var user = await _users.FindByIdAsync(User.FindFirst("sub")!.Value);
        if (user is null) return NotFound();

        var roles = await _users.GetRolesAsync(user);
        return Ok(new ProfileResponse(user.Id, user.FullName, user.Email!, roles, user.IsActive, user.CreatedAt));
    }

    // 6) PUT /api/auth/profile – change my name and phone.
    [Authorize]
    [HttpPut("profile")]
    public async Task<IActionResult> UpdateProfile(UpdateProfileRequest request)
    {
        var user = await _users.FindByIdAsync(User.FindFirst("sub")!.Value);
        if (user is null) return NotFound();
        user.FullName = request.FullName;
        user.PhoneNumber = request.PhoneNumber;
        var result = await _users.UpdateAsync(user);
        if (!result.Succeeded) return BadRequest(new { errors = result.Errors.Select(e => e.Description) });
        var roles = await _users.GetRolesAsync(user);
        return Ok(new ProfileResponse(user.Id, user.FullName, user.Email!, roles, user.IsActive, user.CreatedAt));
    }

    // 7) POST /api/auth/change-password – needs the current password.
    [Authorize]
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request)
    {
        var user = await _users.FindByIdAsync(User.FindFirst("sub")!.Value);
        if (user is null) return NotFound();
        var result = await _users.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded) return BadRequest(new { message = "Password not changed.", errors = result.Errors.Select(e => e.Description) });
        return NoContent();
    }

    // Makes both tokens for a user.
    private async Task<AuthResponse> BuildAuthResponse(ApplicationUser user)
    {
        var roles = await _users.GetRolesAsync(user);
        var (accessToken, expiresAt) = _tokens.CreateAccessToken(user, roles);
        var refreshToken = await _tokens.CreateRefreshTokenAsync(user.Id);
        return new AuthResponse(accessToken, expiresAt, refreshToken, user.FullName, user.Email!, roles);
    }
}
