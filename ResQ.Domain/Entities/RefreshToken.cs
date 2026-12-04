namespace ResQ.Domain.Entities;

// RefreshTokens table – lets a user stay logged in without typing the password again.
public class RefreshToken
{
    // PK.
    public int RefreshTokenId { get; set; }

    // FK -> Users (owner).
    public string UserId { get; set; } = "";
    public ApplicationUser? User { get; set; }

    // We save only the HASH of the token, never the real token.
    public string TokenHash { get; set; } = "";

    // After this date the token cannot be used.
    public DateTime ExpiresAt { get; set; }

    // Set when the user logs out (token cancelled).
    public DateTime? RevokedAt { get; set; }
}
