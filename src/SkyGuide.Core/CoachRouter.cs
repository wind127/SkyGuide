namespace SkyGuide.Core;

/// <summary>Resolve simple, verifiable steps locally. Return null when the configured model is needed.</summary>
public sealed class CoachRouter
{
    private readonly LocalCoach _local = new();

    public async Task<Guide?> TryLocalAsync(Lesson lesson, Scene scene, bool modelEnabled, bool preferLocal,
        CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        if (GuidancePolicy.IsSensitive(lesson, scene)) return GuidancePolicy.Private(lesson.English);
        if (!modelEnabled) return await _local.AdviseAsync(lesson, scene, cancellation);

        var answer = await _local.AdviseAsync(lesson, scene, cancellation);
        if (answer.Kind == GuideKind.Review) return answer;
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
        string[] keywords = ["为什么", "解释", "区别", "原理", "什么意思", "什么是", "是什么", "作用", "含义", "优缺点",
            "快捷键", "有何不同", "哪个好", "哪种格式", "why", "explain", "what is", "what does", "difference", "shortcut"];
        return keywords.Any(text.Contains);
    }
}
