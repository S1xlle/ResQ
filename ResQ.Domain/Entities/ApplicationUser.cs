using Microsoft.AspNetCore.Identity;

namespace ResQ.Domain.Entities;

// Users table (AspNetUsers) – every account: Citizen, Administrator, Response Team.
// IdentityUser already has: Id (PK), Email, PhoneNumber, PasswordHash (password is hashed).
public class ApplicationUser : IdentityUser
{
    // Full name of the user.
    public string FullName { get; set; } = "";

    // false = the admin deactivated this account (cannot log in).
    public bool IsActive { get; set; } = true;

    // When the account was created.
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation: incidents reported by this user (one user -> many incidents).
    public ICollection<Incident> ReportedIncidents { get; set; } = new List<Incident>();

    // Navigation: teams this user belongs to (many-to-many through TeamMembers).
    public ICollection<TeamMember> TeamMemberships { get; set; } = new List<TeamMember>();
}
