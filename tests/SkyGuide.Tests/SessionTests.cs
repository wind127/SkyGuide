using SkyGuide.Core;

namespace SkyGuide.Tests;

public class SessionTests
{
    private static readonly Guide Step = new(GuideKind.Step, "Choose File", "Find export here.");

    [Fact]
    public void RejectsLateAndDuplicateResultsDespiteNonCooperativeProvider()
    {
        using var session = new LessonSession();
        Assert.Null(session.BeginObservation());
        session.Start("Export", false);
        var stale = session.BeginObservation()!;
        session.Invalidate();
        var current = session.BeginObservation()!;
        Assert.True(stale.Cancellation.IsCancellationRequested);
        Assert.False(session.TryCommit(stale, Step));
        Assert.True(session.TryCommit(current, Step));
        Assert.False(session.TryCommit(current, Step));
        session.Ask("Why?");
        var asked = session.BeginObservation()!;
        Assert.Equal("Why?", asked.Lesson.Current);
        Assert.Equal(Step, asked.Lesson.Previous);
        Assert.Single(asked.Lesson.History!);
        session.Pause();
        Assert.True(asked.Cancellation.IsCancellationRequested);
        Assert.Null(session.BeginObservation());
        session.Resume();
        Assert.False(session.TryCommit(asked, Step));
        var resumed = session.BeginObservation()!;
        Assert.Equal("Why?", resumed.Lesson.Current);
        session.Stop();
        session.Start("Something new", true);
        Assert.False(session.TryCommit(resumed, Step));
        Assert.Null(session.Current);
        Assert.Empty(session.BeginObservation()!.Lesson.History!);
    }

    [Fact]
    public void CancellationDoesNotRefundAnExternalRequest()
    {
        using var session = new LessonSession();
        session.Start("export", true);
        for (int i = 0; i < LessonSession.Batch; i++)
        {
            var ticket = session.BeginObservation()!;
            Assert.True(session.ReserveModelCall(ticket));
            Assert.False(session.ReserveModelCall(ticket));
            session.Invalidate();
        }
        Assert.False(session.ReserveModelCall(session.BeginObservation()!));
        session.Pause();
        session.Resume();
        Assert.Equal(SessionState.Paused, session.State);
        session.AuthorizeNextBatch();
        session.Resume();
        Assert.NotNull(session.BeginObservation());
    }

    [Fact]
    public void DetectsConsecutiveInterruptedRequestsButDoesNotCountIdleOrLocalWork()
    {
        using var s = new LessonSession();
        s.Start("Learn", true);
        for (int i = 0; i < 20; i++)
        {
            s.BeginObservation();
            Assert.False(s.InvalidateFrame());
        }
        for (int i = 1; i <= 3; i++)
        {
            Assert.True(s.ReserveModelCall(s.BeginObservation()!));
            Assert.Equal(i == 3, s.InvalidateFrame());
            Assert.Equal(i == 3, s.InvalidateFrame());
        }
        s.Pause();
        s.Resume();
        Assert.True(s.ReserveModelCall(s.BeginObservation()!));
        Assert.False(s.InvalidateFrame());
        Assert.Equal(LessonSession.Batch - 4, s.Remaining);
    }

    [Fact]
    public void RecentTurnsAreBoundedAndNewFramesReturnToOriginalTask()
    {
        using var session = new LessonSession();
        session.Start("Export PNG", false);
        for (int i = 0; i < 12; i++)
        {
            session.Ask("Question " + i);
            Assert.True(session.TryCommit(session.BeginObservation()!, Step));
        }
        var next = session.BeginObservation()!;
        Assert.Equal(4, next.Lesson.History!.Count);
        Assert.Equal("Question 8", next.Lesson.History[0].Question);
        Assert.Equal("Export PNG", next.Lesson.Current);
    }
}
