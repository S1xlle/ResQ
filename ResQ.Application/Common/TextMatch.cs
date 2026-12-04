namespace ResQ.Application.Common;

public static class TextMatch
{
    private static readonly char[] Separators = { ' ', ',', '.', '!', '?', ';', ':', '-', '\n', '\r', '\t', '(', ')' };

    // How many words two texts share (Jaccard: common words / all words), 0..1.
    public static double Similarity(string a, string b)
    {
        static HashSet<string> Words(string s) => s.ToLowerInvariant()
            .Split(Separators, StringSplitOptions.RemoveEmptyEntries).Where(w => w.Length > 2).ToHashSet();
        var wa = Words(a);
        var wb = Words(b);
        if (wa.Count == 0 || wb.Count == 0) return 0;
        return (double)wa.Intersect(wb).Count() / wa.Union(wb).Count();
    }
}
