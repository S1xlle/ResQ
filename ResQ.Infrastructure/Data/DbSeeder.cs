using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ResQ.Domain.Entities;
using ResQ.Domain.Enums;

namespace ResQ.Infrastructure.Data;

// The 3 roles of ResQ. Use these constants instead of typing the text by hand.
public static class Roles
{
    public const string Admin = "Admin";
    public const string Citizen = "Citizen";
    public const string ResponseTeam = "ResponseTeam";

    public static readonly string[] All = { Admin, Citizen, ResponseTeam };
}

// Runs once when the API starts: creates the roles and the first accounts if they don't exist yet.
public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DbSeeder");

        // 0) Apply new migrations automatically (adds new columns; never deletes data).
        var db = scope.ServiceProvider.GetRequiredService<ResQDbContext>();
        if (db.Database.IsRelational()) await db.Database.MigrateAsync();

        // 1) Roles
        foreach (var role in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));
        }

        // 2) Accounts – passwords come from User Secrets (Seed:AdminPassword, Seed:TeamPassword), never from code.
        await CreateUserAsync(userManager, logger, "admin@resq.local", "ResQ Admin", config["Seed:AdminPassword"], Roles.Admin);
        await CreateUserAsync(userManager, logger, "team@resq.local", "Test Response Team", config["Seed:TeamPassword"], Roles.ResponseTeam);

        // 3) Demo citizen with ready reports (for showing the site on a new computer).
        //    Only when Seed:DemoPassword is set in User Secrets, and only once.
        await SeedDemoAsync(db, userManager, logger, config["Seed:DemoPassword"]);

        // 4) Optional, for one run only: Seed:ResetPasswords=true makes the existing accounts use the
        //    passwords from User Secrets again (handy when moving to the class computer). Off by default.
        if (config.GetValue<bool>("Seed:ResetPasswords"))
        {
            await ResetPasswordAsync(userManager, logger, "admin@resq.local", config["Seed:AdminPassword"]);
            await ResetPasswordAsync(userManager, logger, "team@resq.local", config["Seed:TeamPassword"]);
            await ResetPasswordAsync(userManager, logger, "demo@resq.local", config["Seed:DemoPassword"]);
        }
    }

    private static async Task ResetPasswordAsync(UserManager<ApplicationUser> userManager, ILogger logger, string email, string? password)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null || string.IsNullOrWhiteSpace(password)) return;
        // Check the new password first, so the account never ends up without a password.
        foreach (var v in userManager.PasswordValidators)
        {
            var check = await v.ValidateAsync(userManager, user, password);
            if (!check.Succeeded) { logger.LogWarning("New password for {Email} is too weak.", email); return; }
        }
        await userManager.RemovePasswordAsync(user);
        var result = await userManager.AddPasswordAsync(user, password);
        if (result.Succeeded) logger.LogInformation("Password reset for {Email}.", email);
        else logger.LogWarning("Could not reset {Email}: {Errors}", email, string.Join(", ", result.Errors.Select(e => e.Description)));
    }

    // demo@resq.local gets 3 reports: one closed (with before/after photos), one in progress, one new.
    private static async Task SeedDemoAsync(ResQDbContext db, UserManager<ApplicationUser> userManager, ILogger logger, string? password)
    {
        if (string.IsNullOrWhiteSpace(password) || await userManager.FindByEmailAsync("demo@resq.local") is not null) return;
        await CreateUserAsync(userManager, logger, "demo@resq.local", "Demo Citizen", password, Roles.Citizen);
        var demo = await userManager.FindByEmailAsync("demo@resq.local");
        if (demo is null) return;
        var admin = await userManager.FindByEmailAsync("admin@resq.local");
        var teamUser = await userManager.FindByEmailAsync("team@resq.local");

        // A team to do the work: the team of team@resq.local, or a new one.
        var team = teamUser is null ? null : await db.TeamMembers.Where(m => m.UserId == teamUser.Id).Select(m => m.Team).FirstOrDefaultAsync();
        if (team is null)
        {
            team = new ResponseTeam { TeamName = "Doha Response Team", Department = "Roads and Drainage", Description = "Demo team",
                BaseLatitude = 25.2854m, BaseLongitude = 51.5310m, IsAvailable = true };
            db.ResponseTeams.Add(team);
            await db.SaveChangesAsync();
            if (teamUser is not null) { db.TeamMembers.Add(new TeamMember { TeamId = team.TeamId, UserId = teamUser.Id }); await db.SaveChangesAsync(); }
        }

        var now = DateTime.UtcNow;
        var staffId = admin?.Id ?? demo.Id;
        var workerId = teamUser?.Id ?? staffId;
        Incident Make(string reference, string title, string description, int category, int priority, int status, decimal lat, decimal lon, string address, DateTime created)
            => new() { ReferenceNumber = reference, Title = title, Description = description, CategoryId = category, PriorityId = priority, StatusId = status,
                       ReportedByUserId = demo.Id, Latitude = lat, Longitude = lon, Address = address, CreatedAt = created, UpdatedAt = created };

        // 1) Closed: flooding, fixed by the team (before and after photos).
        var flood = Make("RSQ-DEMO-0001", "Street flooded after the rain", "The whole street is under water after the rain. Cars cannot pass.",
            4, 3, 8, 25.2867m, 51.5135m, "Al Sadd, Doha, Qatar", now.AddDays(-3));
        flood.RespondedAt = flood.CreatedAt.AddMinutes(25);
        flood.UpdatedAt = flood.CreatedAt.AddHours(5);
        flood.Updates = new List<IncidentUpdate>
        {
            new() { UpdatedByUserId = demo.Id, Status = "New", Description = "Reported incident RSQ-DEMO-0001.", CreatedAt = flood.CreatedAt },
            new() { UpdatedByUserId = staffId, Status = "Assigned", Description = $"Assigned to team {team.TeamName}.", CreatedAt = flood.CreatedAt.AddMinutes(10) },
            new() { UpdatedByUserId = workerId, Status = "InProgress", Description = "The team is pumping the water out.", CreatedAt = flood.CreatedAt.AddMinutes(25) },
            new() { UpdatedByUserId = workerId, Status = "Resolved", Description = "The water was removed and the drain was cleaned.", CreatedAt = flood.CreatedAt.AddHours(4) },
            new() { UpdatedByUserId = staffId, Status = "Closed", Description = "Checked the photo. Closed.", CreatedAt = flood.CreatedAt.AddHours(5) }
        };
        flood.Assignments = new List<IncidentAssignment> { new() { TeamId = team.TeamId, AssignedByUserId = staffId, AssignedAt = flood.CreatedAt.AddMinutes(10), AssignmentStatus = AssignmentStatus.Completed } };

        // 2) In progress: a pothole, the team is working on it.
        var road = Make("RSQ-DEMO-0002", "Large pothole on the road", "A deep pothole in the right lane. It can damage cars.",
            1, 2, 6, 25.3215m, 51.5280m, "West Bay, Doha, Qatar", now.AddHours(-20));
        road.RespondedAt = road.CreatedAt.AddHours(2);
        road.UpdatedAt = road.CreatedAt.AddHours(2);
        road.Updates = new List<IncidentUpdate>
        {
            new() { UpdatedByUserId = demo.Id, Status = "New", Description = "Reported incident RSQ-DEMO-0002.", CreatedAt = road.CreatedAt },
            new() { UpdatedByUserId = staffId, Status = "Assigned", Description = $"Assigned to team {team.TeamName}.", CreatedAt = road.CreatedAt.AddHours(1) },
            new() { UpdatedByUserId = workerId, Status = "InProgress", Description = "The team closed the lane and started the repair.", CreatedAt = road.CreatedAt.AddHours(2) }
        };
        road.Assignments = new List<IncidentAssignment> { new() { TeamId = team.TeamId, AssignedByUserId = staffId, AssignedAt = road.CreatedAt.AddHours(1), AssignmentStatus = AssignmentStatus.InProgress } };

        // 3) New: garbage, waiting for the admin.
        var garbage = Make("RSQ-DEMO-0003", "Garbage pile on the street", "A big pile of garbage next to the sidewalk. It smells bad.",
            6, 1, 1, 25.2600m, 51.4900m, "Al Rayyan, Qatar", now.AddMinutes(-40));
        garbage.Updates = new List<IncidentUpdate>
        {
            new() { UpdatedByUserId = demo.Id, Status = "New", Description = "Reported incident RSQ-DEMO-0003.", CreatedAt = garbage.CreatedAt }
        };

        // Photos are in ResQ.API/wwwroot/demo (they come with the project folder).
        void Photo(Incident i, string file, DateTime at) => i.Images.Add(new IncidentImage { FilePath = "/demo/" + file, UploadedAt = at });
        Photo(flood, "flood_before.jpg", flood.CreatedAt);
        Photo(flood, "flood_after.jpg", flood.CreatedAt.AddHours(4));
        Photo(road, "road_before.jpg", road.CreatedAt);
        Photo(garbage, "garbage_before.jpg", garbage.CreatedAt);

        db.Incidents.AddRange(flood, road, garbage);
        await db.SaveChangesAsync();
        logger.LogInformation("Demo citizen and 3 demo reports were added.");
    }

    private static async Task CreateUserAsync(UserManager<ApplicationUser> userManager, ILogger logger,
        string email, string fullName, string? password, string role)
    {
        if (await userManager.FindByEmailAsync(email) is not null) return; // already exists

        if (string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("Seed password for {Email} is missing in User Secrets – account not created.", email);
            return;
        }

        var user = new ApplicationUser { UserName = email, Email = email, FullName = fullName, EmailConfirmed = true };
        var result = await userManager.CreateAsync(user, password);
        if (result.Succeeded)
            await userManager.AddToRoleAsync(user, role);
        else
            logger.LogWarning("Could not create {Email}: {Errors}", email, string.Join(", ", result.Errors.Select(e => e.Description)));
    }
}
