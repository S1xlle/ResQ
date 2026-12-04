namespace ResQ.Web.Models;

// Small helpers for colors and labels in the pages.
public static class Ui
{
    public static string StatusClass(string? status) => status switch
    {
        "New" => "st st-new",
        "UnderReview" => "st st-review",
        "Approved" => "st st-approved",
        "Rejected" => "st st-rejected",
        "Assigned" => "st st-assigned",
        "InProgress" => "st st-progress",
        "Resolved" => "st st-done",
        "Closed" => "st st-done",
        "Cancelled" => "st st-rejected",
        _ => "st"
    };

    public static string PriorityClass(string? priority) => priority switch
    {
        "Critical" => "pr pr-critical",
        "High" => "pr pr-high",
        "Medium" => "pr pr-medium",
        "Low" => "pr pr-low",
        _ => "pr"
    };

    // Photo of each category (by name; unknown -> other.jpg).
    public static string CategoryImage(string? category) => "/images/" + category switch
    {
        "Road Damage" => "road.jpg",
        "Electrical Hazards" => "electric.jpg",
        "Fire or Smoke" => "fire.jpg",
        "Flooding" => "flood.jpg",
        "Infrastructure Damage" => "building.jpg",
        "Environmental Issues" => "environment.jpg",
        "Public Safety Concerns" => "safety.jpg",
        _ => "other.jpg"
    };

    // How far the incident is: 1 = New ... 5 = Closed, 0 = rejected / cancelled.
    public static int Step(string? status) => status switch
    {
        "New" or "UnderReview" => 1,
        "Approved" => 2,
        "Assigned" => 3,
        "InProgress" => 4,
        "Resolved" => 5,
        "Closed" => 6,
        _ => 0
    };

    static readonly string[] ArabicMonths = { "يناير", "فبراير", "مارس", "أبريل", "مايو", "يونيو", "يوليو", "أغسطس", "سبتمبر", "أكتوبر", "نوفمبر", "ديسمبر" };

    // Dates show with English or Arabic month names (the numbers stay the same).
    // Timeline icon + colour for each problem type.
    public static (string Icon, string Color) CategoryIcon(int id) => id switch
    {
        1 => ("bi-cone-striped", "#6B7280"), 2 => ("bi-lightning-charge-fill", "#E9A800"), 3 => ("bi-fire", "#E2620A"), 4 => ("bi-droplet-fill", "#3B4A9C"),
        5 => ("bi-building", "#8A5A3C"), 6 => ("bi-tree-fill", "#2E8B57"), 7 => ("bi-shield-exclamation", "#B91C1C"), _ => ("bi-three-dots", "#5A6085")
    };

    public static (string Icon, string Color) CategoryIcon(string? name) => CategoryIcon(name switch
    {
        "Road Damage" => 1, "Electrical Hazards" => 2, "Fire or Smoke" => 3, "Flooding" => 4, "Infrastructure Damage" => 5,
        "Environmental Issues" => 6, "Public Safety Concerns" => 7, _ => 8
    });

    // Recent activity: icon + colour from the kind of action.
    public static (string Icon, string Color) ActionIcon(string? action)
    {
        var a = (action ?? "").ToLowerInvariant();
        if (a.Contains("escalat")) return ("bi-alarm-fill", "#B91C1C");
        if (a.Contains("closed") || a.Contains("completed")) return ("bi-check2-circle", "#1F8A55");
        if (a.Contains("approved")) return ("bi-hand-thumbs-up-fill", "#2E8B57");
        if (a.Contains("rejected") || a.Contains("deleted") || a.Contains("deactivat")) return ("bi-x-lg", "#6B7280");
        if (a.Contains("assigned")) return ("bi-truck", "#3B4A9C");
        if (a.Contains("acknowledged")) return ("bi-person-check-fill", "#3B4A9C");
        if (a.Contains("progress")) return ("bi-tools", "#E2620A");
        if (a.Contains("image") || a.Contains("photo")) return ("bi-camera-fill", "#8A5A3C");
        if (a.Contains("priority") || a.Contains("community") || a.Contains("confirmed")) return ("bi-arrow-up", "#E9A800");
        if (a.Contains("created") || a.Contains("reported")) return ("bi-plus-lg", "#EF7D0B");
        return ("bi-pencil-fill", "#5A6085");
    }

    // Two letters for the avatar ("ResQ Admin" -> "RA").
    public static string Initials(string? name)
    {
        var parts = (name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 0 ? "⚙" : string.Concat(parts.Take(2).Select(p => char.ToUpperInvariant(p[0])));
    }

    // "5 min" / "3 h" / "2 days" ago (Arabic or English).
    public static string Ago(DateTime utc)
    {
        var m = (DateTime.UtcNow - DateTime.SpecifyKind(utc, DateTimeKind.Utc)).TotalMinutes;
        var ar = ResQ.Web.Services.Lang.IsArabic;
        if (m < 1) return ar ? "الحين" : "now";
        if (m < 60) return ar ? $"{(int)m} د" : $"{(int)m} min";
        if (m < 1440) return ar ? $"{(int)(m / 60)} س" : $"{(int)(m / 60)} h";
        return ar ? $"{(int)(m / 1440)} يوم" : $"{(int)(m / 1440)} d";
    }

    public static string Local(DateTime utc)
    {
        var d = DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime();
        return ResQ.Web.Services.Lang.IsArabic
            ? $"{d:dd} {ArabicMonths[d.Month - 1]} {d:yyyy}، {d:HH:mm}"
            : d.ToString("dd MMM yyyy, HH:mm", System.Globalization.CultureInfo.InvariantCulture);
    }

    public static readonly (int Id, string Name)[] Statuses =
    {
        (1, "New"), (2, "UnderReview"), (3, "Approved"), (4, "Rejected"), (5, "Assigned"),
        (6, "InProgress"), (7, "Resolved"), (8, "Closed"), (9, "Cancelled")
    };

    // Team stations (base locations) to choose from.
    public static readonly (string Name, decimal Lat, decimal Lng)[] Stations =
    {
        ("Doha Corniche", 25.2930m, 51.5330m), ("West Bay", 25.3210m, 51.5290m), ("Lusail", 25.4200m, 51.4900m),
        ("Qatar University", 25.3750m, 51.4880m), ("Education City", 25.3150m, 51.4400m), ("Al Rayyan", 25.2920m, 51.4240m),
        ("Al Wakrah", 25.1700m, 51.6030m), ("Al Khor", 25.6840m, 51.5050m)
    };

    public static string? StationName(decimal? lat, decimal? lng) =>
        lat is null ? null : Stations.FirstOrDefault(s => s.Lat == lat && s.Lng == lng).Name ?? $"{lat}, {lng}";

    public static readonly (int Id, string Name)[] Priorities = { (1, "Low"), (2, "Medium"), (3, "High"), (4, "Critical") };
}

// Response-time (SLA) badge: due time, when the team started, and the status.
public record SlaVm(DateTime? DueAt, DateTime? RespondedAt, string Status, int EscalationLevel = 0);

// Live tracking block.
public record TrackVm(int IncidentId, string DataUrl, string Title, bool ShowTeamControls = false);

// Photos block (shared by citizen, admin and team pages).
public record PhotosVm(IList<ResQ.Application.DTOs.Incidents.IncidentImageResponse> Images, string ApiBase);

// Dark page header: title, one line under it, and an icon.
public record PageHeadVm(string Title, string? Sub, string Icon);
