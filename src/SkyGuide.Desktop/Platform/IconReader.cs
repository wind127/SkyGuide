using System.Text.RegularExpressions;
using SkyGuide.Core;

namespace SkyGuide.Desktop.Platform;

internal static partial class IconReader
{
    [GeneratedRegex(@"\s*(?:\(|（|\t)\s*(?:ctrl|alt|shift|win|f\d)\b.*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Accelerator();

    public static async Task<Scene> ReadAsync(Lesson lesson, Pixels frame, IReadOnlyList<Label> labels,
        IReadOnlyList<Label> accessible, CancellationToken ct, Action<string>? trace = null)
    {
        ct.ThrowIfCancellationRequested();
        var scene = new Scene(labels);
        var intent = IconIntent.Read(lesson.Current);
        // A settings gear can be the first step of a theme change, even on a toolbar without text.
        if (intent == null && IconIntent.ThemeRequest(lesson.Current) &&
            !CoachRouter.IsExplanation(lesson.Current) && !LocalCoach.HasExplicitTarget(lesson.Current) &&
            !labels.Any(l => GuidancePolicy.Fold(l.Text) is "appearance" or "外观" or "dark" or "深色"))
            intent = IconIntent.Read("Settings");
        if (intent == null || GuidancePolicy.IsSensitive(lesson, scene)) return scene;
        // Literal text lookups must stay literal. A request explicitly naming an icon can use its shape.
        if (LocalCoach.HasExplicitTarget(lesson.Current) &&
            !lesson.Current.Contains("图标") && !lesson.Current.Contains("icon", StringComparison.OrdinalIgnoreCase)
            && !lesson.Current.Contains("button", StringComparison.OrdinalIgnoreCase)) return scene;

        var controls = accessible.Where(l => l.Bounds.IsUnit &&
            intent.MatchesLabel(Accelerator().Replace(l.Text, ""))).Distinct().Take(2).ToArray();
        if (controls.Length > 1) return scene with { AmbiguousIcon = true };
        if (controls.Length == 1)
            return scene with { Icon = new(intent, controls[0].Bounds, true) };

        // A named button is stronger evidence than a shape and needs no template search.
        var named = labels.Where(l => l.Bounds.IsUnit && intent.MatchesLabel(l.Text)).Distinct().Take(2).ToArray();
        if (named.Length > 0 && !lesson.Current.Contains("图标") &&
            !lesson.Current.Contains("icon", StringComparison.OrdinalIgnoreCase))
            return named.Length == 1 ? scene with { Icon = new(intent, named[0].Bounds, Text: true) }
                : scene with { AmbiguousIcon = true };

        if (intent.Kind is IconKind.Minimize or IconKind.Maximize or IconKind.Close)
        {
            var found = await Task.Run(() => CaptionButtons.Enrich(lesson, labels, frame.Bgra, frame.Width, frame.Height), ct);
            if (found.Count > labels.Count) return scene with { Icon = new(intent, found[^1].Bounds) };
            return scene;
        }
        var templates = await IconAtlas.GetAsync(ct);
        var key = intent.Kind == IconKind.Tab ? IconKind.Add : intent.Kind;
        var candidates = await Task.Run(() => IconLocator.Rank(key, frame.Bgra, frame.Width, frame.Height, templates, ct), ct);
        trace?.Invoke($"{key} | " + string.Join(" ", candidates.Take(5).Select(c =>
            $"({c.Bounds.CenterX*frame.Width:F0},{c.Bounds.CenterY*frame.Height:F0}) {c.Bounds.Width*frame.Width:F0}x{c.Bounds.Height*frame.Height:F0} {c.Score:F3} vs {c.Other?.ToString() ?? "text"} {c.Alternative:F3}")));
        return IconLocator.Choose(candidates) is { } target ? scene with { Icon = new(intent, target) } :
            scene with { AmbiguousIcon = IconLocator.Ambiguous(candidates) };
    }
}
