using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ResQ.Domain.Entities;

namespace ResQ.Infrastructure.Data;

// The "index" of our database: which tables exist and how they are connected.
// IdentityDbContext adds the login tables (AspNetUsers, AspNetRoles, AspNetUserRoles, ...).
public class ResQDbContext : IdentityDbContext<ApplicationUser>
{
    public ResQDbContext(DbContextOptions<ResQDbContext> options) : base(options) { }

    // One DbSet = one table.
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Priority> Priorities => Set<Priority>();
    public DbSet<IncidentStatus> IncidentStatuses => Set<IncidentStatus>();
    public DbSet<Incident> Incidents => Set<Incident>();
    public DbSet<IncidentImage> IncidentImages => Set<IncidentImage>();
    public DbSet<ResponseTeam> ResponseTeams => Set<ResponseTeam>();
    public DbSet<TeamMember> TeamMembers => Set<TeamMember>();
    public DbSet<IncidentAssignment> IncidentAssignments => Set<IncidentAssignment>();
    public DbSet<IncidentUpdate> IncidentUpdates => Set<IncidentUpdate>();
    public DbSet<AIAnalysis> AIAnalyses => Set<AIAnalysis>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<IncidentConfirmation> IncidentConfirmations => Set<IncidentConfirmation>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b); // keep the Identity tables

        // ---------- Users ----------
        b.Entity<ApplicationUser>(e =>
        {
            e.Property(u => u.FullName).HasMaxLength(100).IsRequired();
        });

        // ---------- Lookup tables ----------
        b.Entity<Category>(e =>
        {
            e.HasKey(c => c.CategoryId);
            e.Property(c => c.CategoryName).HasMaxLength(100).IsRequired();
            e.HasIndex(c => c.CategoryName).IsUnique();
            e.Property(c => c.Description).HasMaxLength(300);
        });

        b.Entity<Priority>(e =>
        {
            e.HasKey(p => p.PriorityId);
            e.Property(p => p.PriorityName).HasMaxLength(20).IsRequired();
            e.HasIndex(p => p.PriorityName).IsUnique();
            e.ToTable(t => { t.HasCheckConstraint("CK_Priority_Level", "[PriorityLevel] BETWEEN 1 AND 4"); t.HasCheckConstraint("CK_Priority_ResponseMinutes", "[ResponseMinutes] > 0"); });
        });

        b.Entity<IncidentStatus>(e =>
        {
            e.ToTable("IncidentStatuses");
            e.HasKey(s => s.StatusId);
            e.Property(s => s.StatusName).HasMaxLength(30).IsRequired();
            e.HasIndex(s => s.StatusName).IsUnique();
        });

        // ---------- Incidents (main table) ----------
        b.Entity<Incident>(e =>
        {
            e.HasKey(i => i.IncidentId);
            e.Property(i => i.ReferenceNumber).HasMaxLength(20).IsRequired();
            e.HasIndex(i => i.ReferenceNumber).IsUnique();
            e.Property(i => i.Title).HasMaxLength(150).IsRequired();
            e.Property(i => i.Description).HasMaxLength(2000).IsRequired();
            e.Property(i => i.Address).HasMaxLength(300);
            e.Property(i => i.Latitude).HasPrecision(9, 6);
            e.Property(i => i.Longitude).HasPrecision(9, 6);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Incident_Latitude", "[Latitude] BETWEEN -90 AND 90");
                t.HasCheckConstraint("CK_Incident_Longitude", "[Longitude] BETWEEN -180 AND 180");
            });

            // Restrict = you cannot delete a category/user that still has incidents.
            e.HasOne(i => i.Category).WithMany(c => c.Incidents).HasForeignKey(i => i.CategoryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(i => i.Priority).WithMany(p => p.Incidents).HasForeignKey(i => i.PriorityId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(i => i.Status).WithMany(s => s.Incidents).HasForeignKey(i => i.StatusId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(i => i.ReportedByUser).WithMany(u => u.ReportedIncidents).HasForeignKey(i => i.ReportedByUserId).OnDelete(DeleteBehavior.Restrict);

            // Search and filter fields get an index (faster).
            e.HasIndex(i => i.StatusId);
            e.HasIndex(i => i.CreatedAt);
        });

        // Cascade = deleting an incident also deletes its images / updates / analyses.
        b.Entity<IncidentImage>(e =>
        {
            e.HasKey(x => x.ImageId);
            e.Property(x => x.FilePath).HasMaxLength(300).IsRequired();
            e.HasOne(x => x.Incident).WithMany(i => i.Images).HasForeignKey(x => x.IncidentId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<IncidentUpdate>(e =>
        {
            e.HasKey(x => x.UpdateId);
            e.Property(x => x.Description).HasMaxLength(1000).IsRequired();
            e.Property(x => x.Status).HasMaxLength(30).IsRequired();
            e.HasOne(x => x.Incident).WithMany(i => i.Updates).HasForeignKey(x => x.IncidentId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.UpdatedByUser).WithMany().HasForeignKey(x => x.UpdatedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        // "Me too": one confirmation per person per incident.
        b.Entity<IncidentConfirmation>(e =>
        {
            e.HasKey(x => x.ConfirmationId);
            e.HasIndex(x => new { x.IncidentId, x.UserId }).IsUnique();
            e.HasOne(x => x.Incident).WithMany(i => i.Confirmations).HasForeignKey(x => x.IncidentId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<AIAnalysis>(e =>
        {
            e.ToTable("AIAnalyses");
            e.HasKey(x => x.AnalysisId);
            e.Property(x => x.SuggestedCategory).HasMaxLength(100);
            e.Property(x => x.SuggestedPriority).HasMaxLength(20);
            e.Property(x => x.ConfidenceScore).HasPrecision(5, 2);
            e.Property(x => x.Summary).HasMaxLength(500);
            e.Property(x => x.DepartmentRecommendation).HasMaxLength(100);
            e.HasOne(x => x.Incident).WithMany(i => i.AIAnalyses).HasForeignKey(x => x.IncidentId).OnDelete(DeleteBehavior.Cascade);
        });

        // ---------- Teams ----------
        b.Entity<ResponseTeam>(e =>
        {
            e.HasKey(t => t.TeamId);
            e.Property(t => t.TeamName).HasMaxLength(100).IsRequired();
            e.HasIndex(t => t.TeamName).IsUnique();
            e.Property(t => t.Department).HasMaxLength(100).IsRequired();
            e.Property(t => t.Description).HasMaxLength(300);
            e.Property(t => t.BaseLatitude).HasPrecision(9, 6);
            e.Property(t => t.BaseLongitude).HasPrecision(9, 6);
            e.Property(t => t.CurrentLatitude).HasPrecision(9, 6);
            e.Property(t => t.CurrentLongitude).HasPrecision(9, 6);
        });

        // Many-to-many: Users <-> ResponseTeams through TeamMembers.
        b.Entity<TeamMember>(e =>
        {
            e.HasKey(m => m.TeamMemberId);
            e.HasIndex(m => new { m.TeamId, m.UserId }).IsUnique(); // same user cannot join the same team twice
            e.HasOne(m => m.Team).WithMany(t => t.Members).HasForeignKey(m => m.TeamId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(m => m.User).WithMany(u => u.TeamMemberships).HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<IncidentAssignment>(e =>
        {
            e.HasKey(a => a.AssignmentId);
            e.Property(a => a.AssignmentStatus).HasConversion<string>().HasMaxLength(30); // saved as text
            e.HasOne(a => a.Incident).WithMany(i => i.Assignments).HasForeignKey(a => a.IncidentId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(a => a.Team).WithMany(t => t.Assignments).HasForeignKey(a => a.TeamId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(a => a.AssignedByUser).WithMany().HasForeignKey(a => a.AssignedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        // ---------- System tables ----------
        b.Entity<Notification>(e =>
        {
            e.HasKey(n => n.NotificationId);
            e.Property(n => n.Message).HasMaxLength(500).IsRequired();
            e.Property(n => n.NotificationType).HasMaxLength(50).IsRequired();
            e.HasOne(n => n.User).WithMany().HasForeignKey(n => n.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(n => new { n.UserId, n.IsRead });
        });

        b.Entity<AuditLog>(e =>
        {
            e.HasKey(a => a.AuditId);
            e.Property(a => a.Action).HasMaxLength(100).IsRequired();
            e.Property(a => a.EntityName).HasMaxLength(100).IsRequired();
            e.Property(a => a.EntityId).HasMaxLength(50).IsRequired();
            e.HasOne(a => a.User).WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.SetNull);
        });

        b.Entity<RefreshToken>(e =>
        {
            e.HasKey(r => r.RefreshTokenId);
            e.Property(r => r.TokenHash).HasMaxLength(200).IsRequired();
            e.HasIndex(r => r.TokenHash).IsUnique();
            e.HasOne(r => r.User).WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        // ---------- Seed data (added automatically) ----------
        b.Entity<Category>().HasData(
            new Category { CategoryId = 1, CategoryName = "Road Damage", Description = "Potholes, cracks and damaged roads" },
            new Category { CategoryId = 2, CategoryName = "Electrical Hazards", Description = "Fallen poles, exposed wires" },
            new Category { CategoryId = 3, CategoryName = "Fire or Smoke", Description = "Fire or smoke reports" },
            new Category { CategoryId = 4, CategoryName = "Flooding", Description = "Water accumulation and flooding" },
            new Category { CategoryId = 5, CategoryName = "Infrastructure Damage", Description = "Damaged public buildings and facilities" },
            new Category { CategoryId = 6, CategoryName = "Environmental Issues", Description = "Waste, pollution, fallen trees" },
            new Category { CategoryId = 7, CategoryName = "Public Safety Concerns", Description = "Unsafe places or situations" },
            new Category { CategoryId = 8, CategoryName = "Other", Description = "Other community problems" });

        b.Entity<Priority>().HasData(
            new Priority { PriorityId = 1, PriorityName = "Low", ResponseMinutes = 4320, PriorityLevel = 1 },
            new Priority { PriorityId = 2, PriorityName = "Medium", ResponseMinutes = 1440, PriorityLevel = 2 },
            new Priority { PriorityId = 3, PriorityName = "High", ResponseMinutes = 60, PriorityLevel = 3 },
            new Priority { PriorityId = 4, PriorityName = "Critical", ResponseMinutes = 15, PriorityLevel = 4 });

        b.Entity<IncidentStatus>().HasData(
            new IncidentStatus { StatusId = 1, StatusName = "New" },
            new IncidentStatus { StatusId = 2, StatusName = "UnderReview" },
            new IncidentStatus { StatusId = 3, StatusName = "Approved" },
            new IncidentStatus { StatusId = 4, StatusName = "Rejected" },
            new IncidentStatus { StatusId = 5, StatusName = "Assigned" },
            new IncidentStatus { StatusId = 6, StatusName = "InProgress" },
            new IncidentStatus { StatusId = 7, StatusName = "Resolved" },
            new IncidentStatus { StatusId = 8, StatusName = "Closed" },
            new IncidentStatus { StatusId = 9, StatusName = "Cancelled" });
    }
}
