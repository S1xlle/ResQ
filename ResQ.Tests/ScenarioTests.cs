using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR.Client;

namespace ResQ.Tests;

// The 14 required scenarios + cross-role checks, through the real API (HTTP).
public class ScenarioTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _api;
    public ScenarioTests(ApiFactory api) => _api = api;

    private static object Report(string title = "Large pothole", decimal lat = 25.3755m, decimal lng = 51.4890m) => new
    {
        title, description = "Large pothole near the university entrance", categoryId = 1, latitude = lat, longitude = lng, address = "Doha"
    };

    private static async Task<JsonElement> CreateAsync(HttpClient citizen, object? report = null) =>
        await (await citizen.PostAsJsonAsync("/api/incidents", report ?? Report())).JsonAsync();

    private static int Id(JsonElement e) => e.GetProperty("id").GetInt32();

    private async Task<int> TeamAsync(HttpClient admin)
    {
        var team = await (await admin.PostAsJsonAsync("/api/teams", new { teamName = "Team " + Guid.NewGuid().ToString()[..8], department = "Public Works" })).JsonAsync();
        var me = await (await (await _api.TeamAsync()).GetAsync("/api/auth/profile")).JsonAsync();
        (await admin.PostAsJsonAsync($"/api/teams/{Id(team)}/members", new { userId = me.GetProperty("id").GetString() })).EnsureSuccessStatusCode();
        return Id(team);
    }

    [Fact]
    public async Task S01_Register_a_new_citizen()
    {
        var profile = await (await (await _api.CitizenAsync()).GetAsync("/api/auth/profile")).JsonAsync();
        Assert.Equal("Citizen", profile.GetProperty("roles")[0].GetString());
    }

    [Fact]
    public async Task S02_Login_with_valid_credentials_gives_a_JWT()
    {
        var r = await _api.CreateClient().PostAsJsonAsync("/api/auth/login", new { email = "admin@resq.local", password = ApiFactory.AdminPassword });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal(3, (await r.JsonAsync()).GetProperty("accessToken").GetString()!.Split('.').Length);
    }

    [Fact]
    public async Task S03_Login_with_invalid_credentials_is_401() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.CreateClient().PostAsJsonAsync("/api/auth/login", new { email = "admin@resq.local", password = "wrong" })).StatusCode);

    [Theory]
    [InlineData("/api/users")]
    [InlineData("/api/incidents")]
    [InlineData("/api/reports/dashboard")]
    [InlineData("/api/reports/analytics")]
    [InlineData("/api/reports/export?format=csv")]
    [InlineData("/api/audit-logs")]
    [InlineData("/api/teams")]
    [InlineData("/api/assignments/my")]
    public async Task S04_Citizen_on_staff_pages_is_403_and_no_token_is_401(string url)
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await (await _api.CitizenAsync()).GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.CreateClient().GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task S05_Submit_incident_is_saved_with_a_reference_number()
    {
        var citizen = await _api.CitizenAsync();
        var r = await citizen.PostAsJsonAsync("/api/incidents", Report());
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var incident = await r.JsonAsync();
        Assert.StartsWith("RSQ-", incident.GetProperty("referenceNumber").GetString());
        Assert.Equal("New", incident.GetProperty("statusName").GetString());
        Assert.Equal(1, (await (await citizen.GetAsync("/api/incidents/my-reports")).JsonAsync()).GetArrayLength());
    }

    [Fact]
    public async Task S06_Submit_invalid_incident_is_400_with_errors()
    {
        var r = await (await _api.CitizenAsync()).PostAsJsonAsync("/api/incidents", new { title = "", description = "x", categoryId = 1, latitude = 500, longitude = 1 });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.True((await r.JsonAsync()).GetProperty("errors").TryGetProperty("Latitude", out _));
    }

    [Fact]
    public async Task S07_Upload_image_accepts_real_images_only()
    {
        var citizen = await _api.CitizenAsync();
        var id = Id(await CreateAsync(citizen));
        async Task<HttpResponseMessage> Upload(byte[] bytes, string name)
        {
            var part = new ByteArrayContent(bytes);
            part.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            return await citizen.PostAsync($"/api/incidents/{id}/images", new MultipartFormDataContent { { part, "file", name } });
        }
        var good = await Upload(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4, 5, 6, 7, 8, 9 }, "my photo.jpg");
        Assert.Equal(HttpStatusCode.Created, good.StatusCode);
        Assert.DoesNotContain("my photo", (await good.JsonAsync()).GetProperty("url").GetString()); // GUID name
        Assert.Equal(HttpStatusCode.BadRequest, (await Upload("not an image at all"u8.ToArray(), "fake.jpg")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Upload(new byte[] { 0xFF, 0xD8, 0xFF }, "file.pdf")).StatusCode);
    }

    [Fact]
    public async Task S08_Analyze_incident_returns_recommendations_and_saves_them()
    {
        var admin = await _api.AdminAsync();
        var id = Id(await CreateAsync(await _api.CitizenAsync()));
        var r = await admin.PostAsJsonAsync("/api/ai/analyze", new { incidentId = id });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var a = await r.JsonAsync();
        Assert.Equal("Road Damage", a.GetProperty("classification").GetProperty("category").GetString());
        Assert.False(string.IsNullOrEmpty(a.GetProperty("priority").GetProperty("priority").GetString()));
        Assert.False(string.IsNullOrEmpty(a.GetProperty("department").GetProperty("department").GetString()));
        Assert.True((await (await admin.GetAsync($"/api/ai/analysis/{id}")).JsonAsync()).GetArrayLength() >= 1);
    }

    [Fact]
    public async Task S09_AI_unavailable_uses_the_fallback_and_the_incident_is_still_saved()
    {
        var citizen = await _api.CitizenAsync();
        var s = await (await citizen.PostAsJsonAsync("/api/ai/classify", new { title = "Large pothole", description = "near the gate" })).JsonAsync();
        Assert.Equal("Fallback", s.GetProperty("source").GetString());
        Assert.Equal(HttpStatusCode.Created, (await citizen.PostAsJsonAsync("/api/incidents", Report())).StatusCode);
    }

    [Fact]
    public async Task S10_S11_Full_workflow_from_New_to_Closed()
    {
        var admin = await _api.AdminAsync();
        var team = await _api.TeamAsync();
        var citizen = await _api.CitizenAsync();
        var id = Id(await CreateAsync(citizen));
        var teamId = await TeamAsync(admin);

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/api/assignments", new { incidentId = id, teamId })).StatusCode); // not approved yet
        Assert.Equal(HttpStatusCode.OK, (await admin.PatchAsJsonAsync($"/api/incidents/{id}/priority", new { priorityId = 4 })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PatchAsJsonAsync($"/api/incidents/{id}/approve", new { note = "ok" })).StatusCode);
        var created = await admin.PostAsJsonAsync("/api/assignments", new { incidentId = id, teamId });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var a = Id(await created.JsonAsync());

        Assert.Equal(HttpStatusCode.BadRequest, (await team.PatchAsJsonAsync($"/api/assignments/{a}/complete", new { note = "too early" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await citizen.PatchAsJsonAsync($"/api/assignments/{a}/acknowledge", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await team.PatchAsJsonAsync($"/api/assignments/{a}/acknowledge", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await team.PostAsJsonAsync($"/api/assignments/{a}/progress", new { note = "Team arrived" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await team.PatchAsJsonAsync($"/api/assignments/{a}/complete", new { note = "Fixed" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PatchAsJsonAsync($"/api/incidents/{id}/close", new { })).StatusCode);

        var history = (await (await citizen.GetAsync($"/api/incidents/{id}/history")).JsonAsync()).EnumerateArray().Select(h => h.GetProperty("status").GetString()).Distinct().ToList();
        foreach (var s in new[] { "New", "Approved", "Assigned", "InProgress", "Resolved", "Closed" }) Assert.Contains(s, history);
        Assert.Contains("Closed incident", await admin.GetStringAsync("/api/audit-logs?pageSize=100"));
    }

    [Fact]
    public async Task S12_Notification_is_delivered_live_saved_and_emailed()
    {
        var admin = await _api.AdminAsync();
        var got = new TaskCompletionSource<string>();
        await using var hub = new HubConnectionBuilder().WithUrl(new Uri(_api.Server.BaseAddress, "hubs/notifications"), o =>
        {
            o.HttpMessageHandlerFactory = _ => _api.Server.CreateHandler();
            o.Transports = Microsoft.AspNetCore.Http.Connections.HttpTransportType.LongPolling;
            o.AccessTokenProvider = () => Task.FromResult(admin.DefaultRequestHeaders.Authorization!.Parameter);
        }).Build();
        hub.On<JsonElement>("notification", n => { if (n.GetProperty("message").GetString()!.Contains("Live test")) got.TrySetResult(n.GetProperty("type").GetString()!); });
        await hub.StartAsync();

        var incident = await CreateAsync(await _api.CitizenAsync(), Report("Live test"));
        Assert.Equal("NewIncident", await got.Task.WaitAsync(TimeSpan.FromSeconds(20)));
        Assert.Contains("Live test", await admin.GetStringAsync("/api/notifications"));
        Assert.Contains(_api.Emails, e => e.Contains(incident.GetProperty("referenceNumber").GetString()!));
    }

    [Fact]
    public async Task S13_Dashboard_numbers_are_correct()
    {
        var admin = await _api.AdminAsync();
        async Task<int> Total() => (await (await admin.GetAsync("/api/reports/dashboard")).JsonAsync()).GetProperty("totalIncidents").GetInt32();
        var before = await Total();
        await CreateAsync(await _api.CitizenAsync());
        Assert.Equal(before + 1, await Total());
    }

    [Fact]
    public async Task S14_Export_gives_a_CSV_file()
    {
        var incident = await CreateAsync(await _api.CitizenAsync());
        var r = await (await _api.AdminAsync()).GetAsync("/api/reports/export?format=csv");
        Assert.Equal("text/csv", r.Content.Headers.ContentType!.MediaType);
        Assert.Contains(incident.GetProperty("referenceNumber").GetString()!, await r.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Citizen_cannot_see_edit_or_delete_another_citizens_report()
    {
        var owner = await _api.CitizenAsync();
        var other = await _api.CitizenAsync();
        var id = Id(await CreateAsync(owner));
        foreach (var url in new[] { $"/api/incidents/{id}", $"/api/incidents/{id}/history", $"/api/incidents/{id}/images" })
            Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.PutAsJsonAsync($"/api/incidents/{id}", Report())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.DeleteAsync($"/api/incidents/{id}")).StatusCode);
        Assert.Equal(0, (await (await other.GetAsync("/api/incidents/map")).JsonAsync()).GetArrayLength());
        Assert.Equal(1, (await (await owner.GetAsync("/api/incidents/map")).JsonAsync()).GetArrayLength());
    }

    [Fact]
    public async Task Only_near_reports_are_possible_duplicates()
    {
        var citizen = await _api.CitizenAsync();
        var a = Id(await CreateAsync(citizen, Report("Broken road", 24.1000m, 51.1000m)));
        var near = Id(await CreateAsync(citizen, Report("Broken road", 24.1003m, 51.1003m)));
        var far = Id(await CreateAsync(citizen, Report("Broken road", 24.5000m, 51.1000m)));
        var found = (await (await (await _api.AdminAsync()).GetAsync($"/api/ai/duplicates/{a}")).JsonAsync()).EnumerateArray().ToList();
        Assert.Contains(found, x => x.GetProperty("incidentId").GetInt32() == near && x.GetProperty("possibleDuplicate").GetBoolean());
        Assert.DoesNotContain(found, x => x.GetProperty("incidentId").GetInt32() == far);
    }

    [Fact]
    public async Task Refresh_token_works_only_once()
    {
        var client = _api.CreateClient();
        var auth = await (await client.PostAsJsonAsync("/api/auth/login", new { email = "team@resq.local", password = ApiFactory.TeamPassword })).JsonAsync();
        var refreshToken = auth.GetProperty("refreshToken").GetString();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/auth/refresh-token", new { refreshToken })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/refresh-token", new { refreshToken })).StatusCode);
    }

    [Fact]
    public async Task Deactivated_user_cannot_login()
    {
        var admin = await _api.AdminAsync();
        var email = $"d{Guid.NewGuid():N}@test.local";
        var client = _api.CreateClient();
        var auth = await (await client.PostAsJsonAsync("/api/auth/register", new { fullName = "Blocked", email, password = "Citizen!123" })).JsonAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.GetProperty("accessToken").GetString());
        var id = (await (await client.GetAsync("/api/auth/profile")).JsonAsync()).GetProperty("id").GetString();
        Assert.Equal(HttpStatusCode.OK, (await admin.PatchAsJsonAsync($"/api/users/{id}/status", new { isActive = false })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.CreateClient().PostAsJsonAsync("/api/auth/login", new { email, password = "Citizen!123" })).StatusCode);
    }
}

public class DashboardFilterTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _api;
    public DashboardFilterTests(ApiFactory api) => _api = api;

    [Fact]
    public async Task Many_statuses_and_priorities_filter_the_list()
    {
        var admin = await _api.AdminAsync();
        var citizen = await _api.CitizenAsync();
        var a = (await (await citizen.PostAsJsonAsync("/api/incidents", new { title = "Filter test one", description = "Pothole on the road", categoryId = 1, latitude = 23.1, longitude = 52.1 })).JsonAsync()).GetProperty("id").GetInt32();
        var b = (await (await citizen.PostAsJsonAsync("/api/incidents", new { title = "Filter test two", description = "Pothole on the road", categoryId = 1, latitude = 23.2, longitude = 52.2 })).JsonAsync()).GetProperty("id").GetInt32();
        await admin.PatchAsJsonAsync($"/api/incidents/{a}/approve", new { });                // a: Approved (3)
        await admin.PatchAsJsonAsync($"/api/incidents/{b}/priority", new { priorityId = 4 }); // b: New, Critical

        async Task<List<int>> Ids(string q) => (await (await admin.GetAsync("/api/incidents?search=Filter test&pageSize=50" + q)).JsonAsync())
            .GetProperty("items").EnumerateArray().Select(x => x.GetProperty("id").GetInt32()).ToList();

        Assert.Equal(new[] { a }, await Ids("&statusIds=3&statusIds=5"));                   // Pending
        Assert.Equal(new[] { b }, await Ids("&statusIds=1"));                               // New
        Assert.Equal(new[] { b }, await Ids("&priorityIds=3&priorityIds=4"));               // High priority
        Assert.Equal(2, (await Ids("")).Count);                                             // Total
        Assert.Empty(await Ids("&statusIds=7&statusIds=8"));                                // Resolved
    }
}

public class DispatchTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _api;
    public DispatchTests(ApiFactory api) => _api = api;

    private static int Id(JsonElement e) => e.GetProperty("id").GetInt32();

    [Fact]
    public async Task Nearest_team_is_recommended_and_tracked_live_with_response_time()
    {
        var admin = await _api.AdminAsync();
        var team = await _api.TeamAsync();
        var citizen = await _api.CitizenAsync();
        var me = (await (await team.GetAsync("/api/auth/profile")).JsonAsync()).GetProperty("id").GetString();

        // Two stations: one 1 km from the incident, one about 20 km away.
        async Task<int> Team(string n, decimal lat, decimal lng)
        {
            var t = Id(await (await admin.PostAsJsonAsync("/api/teams", new { teamName = n + Guid.NewGuid().ToString()[..6], department = "Civil Defense", baseLatitude = lat, baseLongitude = lng })).JsonAsync());
            await admin.PostAsJsonAsync($"/api/teams/{t}/members", new { userId = me });
            return t;
        }
        var far = await Team("Far ", 22.10m, 50.10m);
        var near = await Team("Near ", 22.009m, 50.00m);
        // A closer team from the wrong department must not be the best match for a fire.
        var road = Id(await (await admin.PostAsJsonAsync("/api/teams", new { teamName = "Road " + Guid.NewGuid().ToString()[..6], department = "Roads and Transport", baseLatitude = 22.001m, baseLongitude = 50.0m })).JsonAsync());
        await admin.PostAsJsonAsync($"/api/teams/{road}/members", new { userId = me });

        var incident = await (await citizen.PostAsJsonAsync("/api/incidents", new { title = "Fire in a house", description = "Smoke from a house", categoryId = 3, latitude = 22.0m, longitude = 50.0m })).JsonAsync();
        var id = Id(incident);
        await admin.PatchAsJsonAsync($"/api/incidents/{id}/priority", new { priorityId = 4 });   // Critical = 15 minutes
        var critical = await (await admin.GetAsync($"/api/incidents/{id}")).JsonAsync();
        var due = critical.GetProperty("dueAt").GetDateTime();
        Assert.InRange((due - critical.GetProperty("createdAt").GetDateTime()).TotalMinutes, 14.9, 15.1);

        var list = (await (await admin.GetAsync($"/api/teams/nearest?incidentId={id}")).JsonAsync()).EnumerateArray().ToList();
        var best = list.Single(x => x.GetProperty("recommended").GetBoolean());
        Assert.Equal(near, best.GetProperty("teamId").GetInt32());
        Assert.InRange(best.GetProperty("distanceKm").GetDouble(), 0.9, 1.1);
        Assert.InRange(best.GetProperty("etaMinutes").GetInt32(), 2, 4);
        Assert.True(best.GetProperty("rightDepartment").GetBoolean());
        var farRow = list.Single(x => x.GetProperty("teamId").GetInt32() == far);
        Assert.True(list.IndexOf(best) < list.IndexOf(farRow));

        await admin.PatchAsJsonAsync($"/api/incidents/{id}/approve", new { });
        var a = Id(await (await admin.PostAsJsonAsync("/api/assignments", new { incidentId = id, teamId = near })).JsonAsync());

        // Station position first, then live GPS from the team's phone.
        var t1 = await (await citizen.GetAsync($"/api/incidents/{id}/tracking")).JsonAsync();
        Assert.False(t1.GetProperty("liveLocation").GetBoolean());
        Assert.Equal(HttpStatusCode.NoContent, (await team.PostAsJsonAsync("/api/teams/my-location", new { latitude = 22.0005m, longitude = 50.0m })).StatusCode);
        var t2 = await (await citizen.GetAsync($"/api/incidents/{id}/tracking")).JsonAsync();
        Assert.True(t2.GetProperty("liveLocation").GetBoolean());
        Assert.Equal(0, t2.GetProperty("etaMinutes").GetInt32()); // about 55 m away = arrived

        // Rules: a citizen can't send locations or see others' tracking.
        Assert.Equal(HttpStatusCode.Forbidden, (await citizen.PostAsJsonAsync("/api/teams/my-location", new { latitude = 1m, longitude = 1m })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await (await _api.CitizenAsync()).GetAsync($"/api/incidents/{id}/tracking")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await citizen.GetAsync($"/api/teams/nearest?incidentId={id}")).StatusCode);

        // Response time is recorded when the work starts.
        await team.PatchAsJsonAsync($"/api/assignments/{a}/acknowledge", new { });
        await team.PostAsJsonAsync($"/api/assignments/{a}/progress", new { note = "On site" });
        var started = await (await admin.GetAsync($"/api/incidents/{id}")).JsonAsync();
        Assert.True(started.GetProperty("respondedAt").GetDateTime() <= due);
        await team.PatchAsJsonAsync($"/api/assignments/{a}/complete", new { note = "Done" });
    }

    [Fact]
    public async Task Late_incidents_are_counted_and_listed()
    {
        var admin = await _api.AdminAsync();
        var citizen = await _api.CitizenAsync();
        var id = (await (await citizen.PostAsJsonAsync("/api/incidents", new { title = "Late test", description = "Old smoke report", categoryId = 3, latitude = 21.0m, longitude = 49.0m })).JsonAsync()).GetProperty("id").GetInt32();
        await admin.PatchAsJsonAsync($"/api/incidents/{id}/priority", new { priorityId = 4 });
        await Wait.ForAnalysisAsync(admin, id);
        using (var scope = _api.Services.CreateScope())   // pretend it was reported 20 minutes ago (Critical = 15)
        {
            var db = scope.ServiceProvider.GetRequiredService<ResQ.Infrastructure.Data.ResQDbContext>();
            var i = await db.Incidents.FindAsync(id);
            i!.CreatedAt = DateTime.UtcNow.AddMinutes(-20);
            await db.SaveChangesAsync();
        }
        Assert.True((await (await admin.GetAsync("/api/reports/dashboard")).JsonAsync()).GetProperty("overdue").GetInt32() >= 1);
        var late = (await (await admin.GetAsync("/api/incidents?overdue=true&pageSize=50")).JsonAsync()).GetProperty("items").EnumerateArray().Select(x => x.GetProperty("id").GetInt32());
        Assert.Contains(id, late);
    }
}

public class AiPriorityRaceTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _api;
    public AiPriorityRaceTests(ApiFactory api) => _api = api;

    [Fact]
    public async Task AI_never_overwrites_the_admin_priority()
    {
        var admin = await _api.AdminAsync();
        var id = (await (await (await _api.CitizenAsync()).PostAsJsonAsync("/api/incidents", new { title = "Small litter", description = "Some graffiti on a wall", categoryId = 6, latitude = 20.5m, longitude = 48.5m })).JsonAsync()).GetProperty("id").GetInt32();
        await admin.PatchAsJsonAsync($"/api/incidents/{id}/priority", new { priorityId = 4 });   // admin: Critical
        await admin.PostAsJsonAsync("/api/ai/analyze", new { incidentId = id });               // AI would say Low
        await Task.Delay(1500);                                                                // let the background analysis finish too
        Assert.Equal("Critical", (await (await admin.GetAsync($"/api/incidents/{id}")).JsonAsync()).GetProperty("priorityName").GetString());
    }
}

public class EscalationTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _api;
    public EscalationTests(ApiFactory api) => _api = api;

    [Fact]
    public async Task Late_incidents_alert_admins_once_per_level()
    {
        var admin = await _api.AdminAsync();
        var id = (await (await (await _api.CitizenAsync()).PostAsJsonAsync("/api/incidents", new { title = "Escalation test", description = "Smoke in a store", categoryId = 3, latitude = 19.5m, longitude = 47.5m })).JsonAsync()).GetProperty("id").GetInt32();
        await admin.PatchAsJsonAsync($"/api/incidents/{id}/priority", new { priorityId = 4 }); // Critical = 15 min
        await Wait.ForAnalysisAsync(admin, id);

        async Task Age(int minutes)
        {
            using var scope = _api.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ResQ.Infrastructure.Data.ResQDbContext>();
            (await db.Incidents.FindAsync(id))!.CreatedAt = DateTime.UtcNow.AddMinutes(-minutes);
            await db.SaveChangesAsync();
        }
        async Task<int> Check()
        {
            using var scope = _api.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<ResQ.Application.Interfaces.IEscalationService>().CheckAsync();
        }
        async Task<int> Level() => (await (await admin.GetAsync($"/api/incidents/{id}")).JsonAsync()).GetProperty("escalationLevel").GetInt32();

        await Age(10); await Check(); Assert.Equal(0, await Level());        // still on time
        await Age(20); await Check(); Assert.Equal(1, await Level());        // late
        await Check(); Assert.Equal(1, await Level());                       // not sent twice
        await Age(40); await Check(); Assert.Equal(2, await Level());        // still late after double the time
        var bell = await admin.GetStringAsync("/api/notifications");
        Assert.Contains("Response time passed", bell);
        Assert.Contains("STILL LATE", bell);
        Assert.Contains("Automatic alert", await admin.GetStringAsync($"/api/incidents/{id}/history"));
    }
}

public static class Wait
{
    // The automatic AI analysis runs in the background; wait for it so it can't overwrite test changes (in-memory database).
    public static async Task ForAnalysisAsync(HttpClient admin, int id)
    {
        for (var k = 0; k < 50; k++)
        {
            if ((await (await admin.GetAsync($"/api/ai/analysis/{id}")).JsonAsync()).GetArrayLength() > 0) return;
            await Task.Delay(100);
        }
    }
}

// "Me too", live city pulse, risk forecast.
public class CommunityTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _api;
    public CommunityTests(ApiFactory api) => _api = api;

    [Fact]
    public async Task Me_too_counts_once_per_person_and_raises_priority()
    {
        var admin = await _api.AdminAsync();
        var owner = await _api.CitizenAsync();
        var id = (await (await owner.PostAsJsonAsync("/api/incidents", new { title = "Litter in the park", description = "Bags of rubbish near the benches", categoryId = 6, latitude = 18.5m, longitude = 46.5m })).JsonAsync()).GetProperty("id").GetInt32();
        await Wait.ForAnalysisAsync(admin, id);
        await admin.PatchAsJsonAsync($"/api/incidents/{id}/priority", new { priorityId = 1 }); // Low

        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsync($"/api/incidents/{id}/confirm", null)).StatusCode); // not my own
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsync($"/api/incidents/{id}/confirm", null)).StatusCode);  // citizens only

        var near = await (await (await _api.CitizenAsync()).GetAsync("/api/incidents/nearby?latitude=18.5001&longitude=46.5001")).JsonAsync();
        Assert.Contains(near.EnumerateArray(), n => n.GetProperty("id").GetInt32() == id);

        JsonElement last = default;
        for (var k = 1; k <= 5; k++)
        {
            var c = await _api.CitizenAsync();
            last = await (await c.PostAsync($"/api/incidents/{id}/confirm", null)).JsonAsync();
            if (k == 1) Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsync($"/api/incidents/{id}/confirm", null)).StatusCode); // only once
            if (k == 3) Assert.Equal("Medium", last.GetProperty("priorityName").GetString());
        }
        Assert.Equal(5, last.GetProperty("confirmCount").GetInt32());
        Assert.Equal("High", last.GetProperty("priorityName").GetString());
    }

    [Fact]
    public async Task Pulse_is_public_and_risk_is_admin_only()
    {
        var guest = _api.CreateClient();
        var pulse = await guest.GetAsync("/api/public/pulse");
        Assert.Equal(HttpStatusCode.OK, pulse.StatusCode);
        Assert.DoesNotContain("title", (await pulse.Content.ReadAsStringAsync()).ToLower()); // no private data

        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.GetAsync("/api/reports/risk")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await (await _api.CitizenAsync()).GetAsync("/api/reports/risk")).StatusCode);
        var risk = await (await (await _api.AdminAsync()).GetAsync("/api/reports/risk")).JsonAsync();
        Assert.True(risk.GetProperty("spots").GetArrayLength() >= 0);
    }
}
