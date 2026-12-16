using SkyGuide.Core;

namespace SkyGuide.Tests;

public class RoutingTests
{
    private static readonly Scene Menu = new([new("Export", new(.7, .1, .16, .1))]);

    [Fact]
    public async Task ResolvesKnownTargetsButDefersOpenQuestions()
    {
        var router = new CoachRouter();
        Assert.NotNull(await router.TryLocalAsync(new("Export PNG"), Menu, true, true, default));
        Assert.Null(await router.TryLocalAsync(new("Export PNG"), Menu, true, false, default));
        Assert.Null(await router.TryLocalAsync(new("Why export as PNG?"), Menu, true, true, default));
        Assert.Null(await router.TryLocalAsync(new("Export PNG", "Why PNG?"), Menu, true, true, default));
        Assert.Null(await router.TryLocalAsync(new("Select a layer mask"), Menu, true, true, default));
        Assert.NotNull(await router.TryLocalAsync(new("Select a layer mask"), Menu, false, false, default));
    }

    [Fact]
    public async Task KeepsPrivacyChecksOnEvenWhenLocalShortcutsAreDisabled()
    {
        var result = await new CoachRouter().TryLocalAsync(new("Find password"),
            Menu, true, false, default);
        Assert.Equal(GuideKind.Review, result?.Kind);
    }

    [Fact]
    public void SensitiveScreenDoesNotPoisonFutureHistory()
    {
        using var s = new LessonSession();
        s.Start("导出", true);
        var observation = s.BeginObservation()!;
        Assert.True(s.TryCommit(observation, GuidancePolicy.Private(false)));
        var next = s.BeginObservation()!;
        Assert.Empty(next.Lesson.History!);
        Assert.False(GuidancePolicy.IsSensitive(next.Lesson, Menu));
        Assert.Equal(LessonSession.Batch, s.Remaining);
    }
}
