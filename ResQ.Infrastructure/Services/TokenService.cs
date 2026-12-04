using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using ResQ.Application.Interfaces;
using ResQ.Domain.Entities;
using ResQ.Infrastructure.Data;

namespace ResQ.Infrastructure.Services;

// The ticket factory: creates, checks and cancels tokens.
public class TokenService : ITokenService
{
    private readonly IConfiguration _config;
    private readonly ResQDbContext _db;

    public TokenService(IConfiguration config, ResQDbContext db)
    {
        _config = config;
        _db = db;
    }

    public (string Token, DateTime ExpiresAt) CreateAccessToken(ApplicationUser user, IList<string> roles)
    {
        var minutes = _config.GetValue("Jwt:AccessTokenMinutes", 15);
        var expiresAt = DateTime.UtcNow.AddMinutes(minutes);

        // Claims = the information written on the ticket.
        var claims = new List<Claim>
        {
            new("sub", user.Id),               // who
            new("email", user.Email ?? ""),
            new("name", user.FullName),
        };
        claims.AddRange(roles.Select(r => new Claim("role", r))); // what they are allowed to do

        // The stamp: signed with our secret key from User Secrets.
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_config["Jwt:Key"]!));

        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Issuer = _config["Jwt:Issuer"],
            Audience = _config["Jwt:Audience"],
            Expires = expiresAt,
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
        };

        return (new JsonWebTokenHandler().CreateToken(descriptor), expiresAt);
    }

    public async Task<string> CreateRefreshTokenAsync(string userId)
    {
        // 64 random bytes – impossible to guess.
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));

        _db.RefreshTokens.Add(new RefreshToken
        {
            UserId = userId,
            TokenHash = Hash(token), // save the hash, never the real token
            ExpiresAt = DateTime.UtcNow.AddDays(_config.GetValue("Jwt:RefreshTokenDays", 7))
        });
        await _db.SaveChangesAsync();

        return token; // the real token goes only to the user
    }

    public async Task<ApplicationUser?> UseRefreshTokenAsync(string refreshToken)
    {
        var hash = Hash(refreshToken);
        var stored = await _db.RefreshTokens.Include(r => r.User).FirstOrDefaultAsync(r => r.TokenHash == hash);

        // Not found, cancelled, or expired -> refused.
        if (stored is null || stored.RevokedAt is not null || stored.ExpiresAt <= DateTime.UtcNow)
            return null;

        // One use only: cancel the old one (a new one will be created).
        stored.RevokedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return stored.User;
    }

    public async Task<bool> RevokeRefreshTokenAsync(string refreshToken, string userId)
    {
        var hash = Hash(refreshToken);
        var stored = await _db.RefreshTokens.FirstOrDefaultAsync(r => r.TokenHash == hash && r.UserId == userId);
        if (stored is null || stored.RevokedAt is not null) return false;

        stored.RevokedAt = DateTime.UtcNow; // logout
        await _db.SaveChangesAsync();
        return true;
    }

    // SHA-256 = one-way: we can't turn the hash back into the token.
    private static string Hash(string value) =>
        Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
