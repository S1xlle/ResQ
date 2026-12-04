using ResQ.Domain.Entities;

namespace ResQ.Application.Interfaces;

// The "ticket factory". The real code is in ResQ.Infrastructure/Services/TokenService.cs.
public interface ITokenService
{
    // Makes the short access token (JWT) with the user's id, email and roles inside.
    (string Token, DateTime ExpiresAt) CreateAccessToken(ApplicationUser user, IList<string> roles);

    // Makes a long random refresh token. Only its HASH is saved in the database.
    Task<string> CreateRefreshTokenAsync(string userId);

    // Checks a refresh token. If valid: cancels it (one use only) and returns its owner.
    Task<ApplicationUser?> UseRefreshTokenAsync(string refreshToken);

    // Logout: sets RevokedAt so the token cannot be used again.
    Task<bool> RevokeRefreshTokenAsync(string refreshToken, string userId);
}
