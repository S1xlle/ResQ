using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ResQ.Application.Interfaces;
using ResQ.Domain.Entities;
using ResQ.Infrastructure.Data;
using ResQ.Infrastructure.Services;

namespace ResQ.Infrastructure;

// Registers everything from the Infrastructure layer in one line: builder.Services.AddInfrastructure(...)
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        // The connection string comes from User Secrets (never from GitHub).
        var connectionString = configuration.GetConnectionString("ResQDb")
            ?? throw new InvalidOperationException("Connection string 'ResQDb' is missing. Add it with dotnet user-secrets.");

        services.AddDbContext<ResQDbContext>(options => options.UseSqlServer(connectionString));

        // ASP.NET Core Identity: users, roles, hashed passwords.
        services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.Password.RequiredLength = 8;
                options.User.RequireUniqueEmail = true;
            })
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ResQDbContext>();

        // The ticket factory (JWT + refresh tokens).
        services.AddScoped<ITokenService, TokenService>();

        // The incidents kitchen (all incident rules and database work).
        services.AddScoped<IIncidentService, IncidentService>();

        // The calculator for the admin dashboard and reports.
        services.AddScoped<IReportService, ReportService>();

        // The security camera (audit logs).
        services.AddScoped<IAuditService, AuditService>();

        // The incident life cycle: approve, reject, assign, team steps, close.
        services.AddScoped<IWorkflowService, WorkflowService>();

        // Nearest team, live team location, tracking.
        services.AddScoped<IDispatchService, DispatchService>();

        // Live city pulse, "Me too" and the risk forecast.
        services.AddScoped<ICommunityService, CommunityService>();

        // AI (Gemini) with a typed HttpClient. The key is in User Secrets (Ai:ApiKey).
        services.AddHttpClient<ResQ.Infrastructure.Ai.GeminiClient>(client =>
        {
            client.BaseAddress = new Uri(configuration["Ai:BaseUrl"] ?? "https://generativelanguage.googleapis.com/");
            client.Timeout = TimeSpan.FromSeconds(60); // each call sets its own shorter limit (GeminiClient)
        });
        services.AddScoped<IAiService, ResQ.Infrastructure.Ai.AiService>();

        // Automatic AI analysis in the background after an incident is submitted.
        services.AddSingleton<ResQ.Infrastructure.Ai.AnalysisQueue>();
        services.AddSingleton<IAnalysisQueue>(sp => sp.GetRequiredService<ResQ.Infrastructure.Ai.AnalysisQueue>());
        services.AddHostedService<ResQ.Infrastructure.Ai.AnalysisWorker>();

        // Escalation: every minute, late incidents alert the admins and the team.
        services.AddScoped<IEscalationService, EscalationService>();
        services.AddHostedService<EscalationWorker>();

        // Live notifications (SignalR) + emails (Brevo). One class handles all incident events.
        services.AddSignalR();
        services.AddHttpClient<IEmailService, ResQ.Infrastructure.Notifications.EmailService>(client =>
        {
            client.BaseAddress = new Uri("https://api.brevo.com/");
            client.Timeout = TimeSpan.FromSeconds(15);
        });
        services.AddScoped<ResQ.Infrastructure.Notifications.IncidentEvents>();
        services.AddScoped<IIncidentEvents>(sp => sp.GetRequiredService<ResQ.Infrastructure.Notifications.IncidentEvents>());
        services.AddScoped<INotificationService>(sp => sp.GetRequiredService<ResQ.Infrastructure.Notifications.IncidentEvents>());

        // Maps: OpenStreetMap Nominatim (generic User-Agent, 1 request/second, cached).
        services.AddMemoryCache();
        services.AddHttpClient<IGeocodingService, GeocodingService>(client =>
        {
            client.BaseAddress = new Uri("https://nominatim.openstreetmap.org/");
            client.DefaultRequestHeaders.UserAgent.ParseAdd("ResQ-StudentProject/1.0");
            client.Timeout = TimeSpan.FromSeconds(10);
        });

        return services;
    }
}
