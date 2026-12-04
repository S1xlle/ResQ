using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using ResQ.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

// Database (SQL Server + EF Core) and Identity – see ResQ.Infrastructure/DependencyInjection.cs
builder.Services.AddInfrastructure(builder.Configuration);

// Uploaded photos are saved in ResQ.API/wwwroot/uploads (with random GUID names).
var webRoot = Path.Combine(builder.Environment.ContentRootPath, "wwwroot");
Directory.CreateDirectory(webRoot);
builder.Services.AddSingleton<ResQ.Application.Interfaces.IFileStorage>(new ResQ.Infrastructure.Services.LocalFileStorage(webRoot));

// ---------- JWT Authentication ----------
// The secret key is in User Secrets (Jwt:Key). Issuer/Audience are in appsettings.json.
var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("Jwt:Key is missing. Add it with dotnet user-secrets.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        // Keep claim names short ("sub", "role") exactly as TokenService writes them.
        options.MapInboundClaims = false;

        // Every request with a token is checked against these rules.
        options.TokenValidationParameters = new TokenValidationParameters
        {
            NameClaimType = "name",
            RoleClaimType = "role",           // [Authorize(Roles = "Admin")] reads this claim
            ValidateIssuer = true,            // who made the token?
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidateAudience = true,          // who is it for?
            ValidAudience = builder.Configuration["Jwt:Audience"],
            ValidateLifetime = true,          // expired?
            ClockSkew = TimeSpan.Zero,
            ValidateIssuerSigningKey = true,  // signed with OUR key?
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
        };

        // SignalR (live notifications) can't send headers from the browser,
        // so the token comes in the URL – only for the hub address.
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var token = context.Request.Query["access_token"];
                if (!string.IsNullOrEmpty(token) && context.HttpContext.Request.Path.StartsWithSegments("/hubs"))
                    context.Token = token;
                return Task.CompletedTask;
            }
        };
    });
builder.Services.AddAuthorization();

// The website (ResQ.Web) connects to the live notifications from the browser.
var webOrigins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? Array.Empty<string>();
builder.Services.AddCors(options => options.AddPolicy("Web", policy =>
    policy.WithOrigins(webOrigins).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));

// Validation: when the data is wrong (Data Annotations on the DTOs), return a tidy 400:
// { "message": "Validation failed.", "errors": { "Title": ["The Title field is required."] } }
builder.Services.AddControllers()
    .ConfigureApiBehaviorOptions(options =>
    {
        options.InvalidModelStateResponseFactory = context =>
        {
            // Broken JSON (missing comma or bracket) -> one simple message.
            if (context.ModelState.Keys.Any(k => k == "$" || k.StartsWith("$.")) &&
                context.ModelState.Values.Any(v => v.Errors.Any(x => x.Exception is System.Text.Json.JsonException || x.ErrorMessage.Contains("JSON"))))
                return new Microsoft.AspNetCore.Mvc.BadRequestObjectResult(new
                {
                    message = "Validation failed.",
                    errors = new Dictionary<string, string[]> { ["json"] = ["The JSON is not valid. Check the commas, quotes and brackets."] }
                });

            var errors = context.ModelState
                .Where(e => e.Value!.Errors.Count > 0)
                .ToDictionary(
                    e => e.Key.StartsWith("$.") ? e.Key[2..] : e.Key,
                    e => e.Value!.Errors.Select(x => string.IsNullOrEmpty(x.ErrorMessage) ? "Invalid value." : x.ErrorMessage).ToArray());
            return new Microsoft.AspNetCore.Mvc.BadRequestObjectResult(new { message = "Validation failed.", errors });
        };
    });
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
// Tell Swagger "this API uses a JWT" -> it shows the Authorize button to paste the token.
builder.Services.AddOpenApi(options => options.AddDocumentTransformer((document, context, ct) =>
{
    document.Components ??= new OpenApiComponents();
    document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
    document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Paste the accessToken from /api/auth/login"
    };
    // Send the token with every request.
    document.Security ??= new List<OpenApiSecurityRequirement>();
    document.Security.Add(new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = new List<string>()
    });
    return Task.CompletedTask;
}));

var app = builder.Build();

// Create the 3 roles + admin + test team account (only if they don't exist yet).
await ResQ.Infrastructure.Data.DbSeeder.SeedAsync(app.Services);

// Configure the HTTP request pipeline.

// FIRST: the error guard – catches any crash and returns a tidy JSON error.
app.UseMiddleware<ResQ.API.Middleware.ExceptionMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    // Test only (Development): a button that crashes on purpose, to show the tidy 500 error.
    app.MapGet("/api/test/crash", () =>
    {
        throw new InvalidOperationException("Test crash: table 'Incidents' at C:\\secret\\path");
    }).WithTags("Test");

    // Swagger UI: a web page to see and test all API endpoints – open /swagger
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "ResQ API v1"));
}

app.UseHttpsRedirection();

// Lets the browser open uploaded photos, e.g. https://localhost:7135/uploads/incidents/<guid>.jpg
app.UseStaticFiles(new StaticFileOptions { FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(webRoot) });

app.UseCors("Web");

app.UseAuthentication(); // 1) who are you? (reads the token)
app.UseAuthorization();  // 2) are you allowed? (checks the role)

app.MapControllers();

// Live notifications: browsers connect here with their JWT.
app.MapHub<ResQ.Infrastructure.Notifications.NotificationHub>("/hubs/notifications");

app.Run();
