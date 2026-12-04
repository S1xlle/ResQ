namespace ResQ.Infrastructure.Ai;

// Simple keyword rules, used when the AI service is unavailable.
// The incident is still saved – it just gets a basic analysis.
public static class KeywordFallback
{
    private static readonly (string Category, string[] Words)[] CategoryWords =
    {
        ("Fire or Smoke", new[] { "fire", "smoke", "burn", "flame", "حريق", "دخان" }),
        ("Flooding", new[] { "flood", "water", "rain", "drain", "sewage", "فيضان", "مياه", "مطر" }),
        ("Road Damage", new[] { "pothole", "road", "street", "crack", "asphalt", "حفرة", "شارع", "طريق" }),
        ("Electrical Hazards", new[] { "wire", "electric", "cable", "pole", "power", "spark", "كهرب", "سلك" }),
        ("Infrastructure Damage", new[] { "bridge", "building", "wall", "collapse", "broken", "مبنى", "جسر", "جدار" }),
        ("Environmental Issues", new[] { "waste", "garbage", "trash", "pollution", "tree", "smell", "نفايات", "شجرة", "تلوث" }),
        ("Public Safety Concerns", new[] { "danger", "unsafe", "accident", "fight", "crime", "خطر", "حادث" }),
    };

    private static readonly string[] CriticalWords = { "explosion", "trapped", "injured", "unconscious", "collapse", "dead", "انفجار", "محاصر", "مصاب" };
    private static readonly string[] HighWords = { "fire", "smoke", "flood", "electric", "spark", "wire", "accident", "danger", "حريق", "خطر" };
    private static readonly string[] LowWords = { "graffiti", "litter", "noise", "small", "minor", "بسيط" };

    public static (string Category, decimal Confidence, string Reason) Classify(string text, IReadOnlyCollection<string> categories)
    {
        var t = text.ToLowerInvariant();
        foreach (var (category, words) in CategoryWords)
        {
            var hit = words.FirstOrDefault(w => t.Contains(w));
            if (hit is not null && categories.Contains(category))
                return (category, 0.5m, $"Keyword rule: the text contains \"{hit}\".");
        }
        return ("Other", 0.2m, "Keyword rule: no known keyword was found.");
    }

    public static (string Priority, string Explanation) Prioritize(string text)
    {
        var t = text.ToLowerInvariant();
        var w = CriticalWords.FirstOrDefault(t.Contains);
        if (w is not null) return ("Critical", $"Keyword rule: \"{w}\" means people may be in danger.");
        w = HighWords.FirstOrDefault(t.Contains);
        if (w is not null) return ("High", $"Keyword rule: \"{w}\" is a serious hazard.");
        w = LowWords.FirstOrDefault(t.Contains);
        if (w is not null) return ("Low", $"Keyword rule: \"{w}\" is a minor issue.");
        return ("Medium", "Keyword rule: no urgent keyword was found.");
    }

    public static string Summarize(string title, string description)
    {
        var s = $"{title.Trim()}: {description.Trim()}";
        return s.Length <= 200 ? s : s[..197] + "...";
    }

    // Category -> the department that usually handles it.
    public static string DepartmentFor(string category) => category switch
    {
        "Fire or Smoke" => "Civil Defense",
        "Flooding" => "Drainage and Water",
        "Road Damage" => "Roads and Transport",
        "Electrical Hazards" => "Electricity",
        "Infrastructure Damage" => "Public Works",
        "Environmental Issues" => "Environment",
        "Public Safety Concerns" => "Police",
        _ => "Municipality"
    };

    public static readonly string[] Departments =
        { "Civil Defense", "Drainage and Water", "Roads and Transport", "Electricity", "Public Works", "Environment", "Police", "Municipality" };
}
