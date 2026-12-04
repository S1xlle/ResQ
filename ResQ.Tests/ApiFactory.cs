using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ResQ.Application.Interfaces;
using ResQ.Infrastructure.Data;
using ResQ.Infrastructure.Services;

namespace ResQ.Tests;

// Runs the real API in memory: a temporary database, no AI key (so the fallback answers) and a fake mailbox.
// Nothing here touches the real ResQDB, and the passwords are only for these tests.
public class ApiFactory : WebApplicationFactory<Program>
{
    public const string AdminPassword = "Adm1n!ForTests", TeamPassword = "T3am!ForTests";
    public ConcurrentBag<string> Emails { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Jwt:Key", "only-for-automatic-tests-0123456789-abcdef");
        builder.UseSetting("ConnectionStrings:ResQDb", "unused");
        builder.UseSetting("Seed:AdminPassword", AdminPassword);
        builder.UseSetting("Seed:TeamPassword", TeamPassword);
        builder.UseSetting("Ai:ApiKey", "");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<ResQDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<ResQDbContext>>();
            var root = new InMemoryDatabaseRoot();
            var name = Guid.NewGuid().ToString();
            services.AddDbContext<ResQDbContext>(o => o.UseInMemoryDatabase(name, root));

            services.RemoveAll<IFileStorage>();
            services.AddSingleton<IFileStorage>(new LocalFileStorage(Path.Combine(Path.GetTempPath(), "resq-tests")));
            services.RemoveAll<IEmailService>();
            services.AddSingleton<IEmailService>(new FakeEmail(Emails));

            using var sp = services.BuildServiceProvider();
            using var scope = sp.CreateScope();
            scope.ServiceProvider.GetRequiredService<ResQDbContext>().Database.EnsureCreated(); // categories, priorities, statuses
        });
    }

    private class FakeEmail(ConcurrentBag<string> box) : IEmailService
    {
        public Task<bool> SendAsync(string toEmail, string toName, string subject, string htmlBody)
        {
            box.Add($"{toEmail}|{subject}");
            return Task.FromResult(true);
        }
    }

    public async Task<HttpClient> LoginAsync(string email, string password)
    {
        var client = CreateClient();
        var auth = await (await client.PostAsJsonAsync("/api/auth/login", new { email, password })).JsonAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.GetProperty("accessToken").GetString());
        return client;
    }

    public Task<HttpClient> AdminAsync() => LoginAsync("admin@resq.local", AdminPassword);
    public Task<HttpClient> TeamAsync() => LoginAsync("team@resq.local", TeamPassword);

    public async Task<HttpClient> CitizenAsync()
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/register", new { fullName = "Test Citizen", email = $"c{Guid.NewGuid():N}@test.local", password = "Citizen!123" });
        var auth = await response.JsonAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.GetProperty("accessToken").GetString());
        return client;
    }
}

public static class Http
{
    public static async Task<JsonElement> JsonAsync(this HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
}
