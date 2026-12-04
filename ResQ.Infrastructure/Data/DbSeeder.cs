using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ResQ.Domain.Entities;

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
