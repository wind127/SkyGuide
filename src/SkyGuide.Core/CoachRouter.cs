namespace SkyGuide.Core;

/// <summary>Resolve simple, verifiable steps locally. Return null when the configured model is needed.</summary>
public sealed class CoachRouter
{
    private readonly LocalCoach _local = new();

    /// <summary>Do not ask a point-only model to answer a tutorial question or choose among duplicate text.</summary>
    public async Task<Guide?> BeforePointAsync(Lesson lesson, Scene scene, bool preferLocal, CancellationToken ct)
    {
        var local = await _local.AdviseAsync(lesson, scene, ct);
        if (scene.AmbiguousIcon || local.Kind is GuideKind.Review or GuideKind.Explain or GuideKind.Done or GuideKind.Diagnose ||
            IsExplanation(lesson.Current) || LocalCoach.HasExplicitTarget(lesson.Current) ||
            lesson.Current.Contains('→') || lesson.Current.Contains("->", StringComparison.Ordinal) ||
            lesson.Current.Contains(" > ", StringComparison.Ordinal) || lesson.Current.Contains('＞') ||
            local.Kind == GuideKind.Step && local.Target == null) return local;
        if (!preferLocal || local.Target == null) return null;
        if (scene.Icon != null) return local;

        // Trust exact control names, menu routes and workflow steps with explicit local evidence.
        // A partial English word match ("view", "file"...) alone should not suppress vision.
        var query = GuidancePolicy.Fold(lesson.Current);
        var label = scene.Labels.FirstOrDefault(l => l.Bounds == local.Target);
        if (label != null)
        {
            var key = GuidancePolicy.Fold(label.Text);
            if (key.Length > 0 && (query == key || IconIntent.Read(lesson.Current) is { } intent &&
                IconIntent.Read(label.Text)?.Kind == intent.Kind)) return local;
        }
        if (query.Contains("export") || query.Contains("导出") || query.Contains("深色") ||
            query.Contains("darkmode") || query.Contains("darktheme")) return local;
        return null;
    }

    public async Task<Guide?> TryLocalAsync(Lesson lesson, Scene scene, bool modelEnabled, bool preferLocal,
        CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        if (GuidancePolicy.IsSensitive(lesson, scene)) return GuidancePolicy.Private(lesson.English);
        if (!modelEnabled) return await _local.AdviseAsync(lesson, scene, cancellation);

        var answer = await _local.AdviseAsync(lesson, scene, cancellation);
        if (scene.AmbiguousIcon || answer.Kind == GuideKind.Review) return answer;
        if (LocalCoach.HasExplicitTarget(lesson.Current) && !IsExplanation(lesson.Current))
            return answer;
        if (!preferLocal || lesson.Question.Length > 0) return null;
        if (answer.Kind == GuideKind.Diagnose) return answer;
        if (IsExplanation(lesson.Goal)) return null;
        return answer.Kind switch
        {
            GuideKind.Step when answer.Target != null => answer,
            GuideKind.Done => answer,
            _ => null
        };
    }

    public static bool IsExplanation(string goal)
    {
        var text = goal.ToLowerInvariant();
        if (text.Contains("shortcut") && IconIntent.Read(text)?.Kind == IconKind.Add) return false;
        string[] keywords = ["为什么", "解释", "区别", "原理", "什么意思", "什么是", "是什么", "作用", "含义", "优缺点",
            "快捷键", "有何不同", "哪个好", "哪种格式", "why", "explain", "what is", "what does", "difference", "shortcut"];
        return keywords.Any(text.Contains);
    }
}
