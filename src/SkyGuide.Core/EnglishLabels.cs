using System.Text.RegularExpressions;
using static SkyGuide.Core.GuidancePolicy;

namespace SkyGuide.Core;

/// <summary>Find a unique control name inside an English request. Avoid treating a verb such as "view" as a menu.</summary>
internal static partial class EnglishLabels
{
    [GeneratedRegex("[a-z0-9]+", RegexOptions.CultureInvariant)]
    private static partial Regex Parts();

    private static string[] Terms(string text) =>
        Parts().Matches(text.ToLowerInvariant()).Select(m => m.Value)
            .Where(s => s is not ("a" or "an" or "the" or "i" or "my" or "me" or "you" or "your" or "this" or "that" or
                "and" or "on" or "in" or "for" or "of" or "to" or "go" or "click" or "tap" or "choose" or "select" or
                "view" or "check" or "show" or "get" or "option" or "please" or "button" or "switch" or "open" or "add"))
            .Select(Stem).ToArray();

    private static string Stem(string s)
    {
        if (s.Length > 7 && s.EndsWith("tion", StringComparison.Ordinal)) return s[..^3];
        return s.Length >= 5 && s.EndsWith('s') && !s.EndsWith("ss", StringComparison.Ordinal)
            && !s.EndsWith("us", StringComparison.Ordinal) ? s[..^1] : s;
    }

    public static Label? Match(string request, IEnumerable<Label> visible)
    {
        var query = Terms(request);
        if (query.Length == 0) return null;
        var folded = Fold(request);
        var candidates = new List<(Label Item, int Score)>();
        var search = new List<Label>();
        foreach (var label in visible)
        {
            var text = label.Text;
            if (text.Length > 64 || text.Any(c => c > 127 && char.IsLetter(c))) continue;
            var terms = Terms(text);
            if (terms.Length == 0) continue;
            if (query.Contains("search") && terms[0] is "search" or "osearch") search.Add(label);
            if (terms.Length > query.Length || !terms.All(query.Contains) || terms.Sum(t => t.Length) < 3) continue;
            var name = Fold(text);
            int score = terms.Length * 100 + (folded == name ? 80 : folded.Contains(name) ? 30 + Math.Min(40, name.Length) : 0);
            candidates.Add((label, score));
        }

        // Search fields commonly contain a scope or placeholder after the magnifier.
        if (query[0] == "search" && search.Count == 1) return search[0];
        if (candidates.Count == 0) return null;
        int best = candidates.Max(x => x.Score);
        var hits = candidates.Where(x => x.Score == best).Select(x => x.Item).ToArray();
        if (hits.Length == 1) return hits[0];
        if (hits.Length != 2) return null;

        // Two distinct, adjacent OCR lines may form a single centered label on a tile.
        var first = hits.MinBy(l => l.Bounds.Y)!;
        var second = hits.MaxBy(l => l.Bounds.Y)!;
        var a = first.Bounds;
        var b = second.Bounds;
        var joined = first.Text + " " + second.Text;
        double h = Math.Max(a.Height, b.Height);
        if (a.Y >= b.Y || b.Y - a.Bottom > .85 * h || b.Y < a.CenterY ||
            Math.Abs(a.CenterX - b.CenterX) > .4 * Math.Min(a.Width, b.Width) ||
            Fold(first.Text) == Fold(second.Text) || !folded.Contains(Fold(joined))) return null;
        double left = Math.Min(a.X, b.X);
        return new(joined, new(left, a.Y, Math.Max(a.Right, b.Right) - left, b.Bottom - a.Y));
    }
}
