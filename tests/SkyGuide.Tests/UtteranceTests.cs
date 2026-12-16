using SkyGuide.Core;

namespace SkyGuide.Tests;

public class UtteranceTests
{
    [Fact]
    public void QuietInputDoesNotTriggerTranscription()
    {
        var samples = new Utterance();
        for (int i = 0; i < 185; i++) samples.Push(new short[800]);
        Assert.True(samples.Finished);
        Assert.Empty(samples.Audio());
    }

    [Fact]
    public void PausesInsideASentenceAreRetained()
    {
        var turn = new Utterance();
        var voice = Enumerable.Repeat((short)3000, 800).ToArray();
        for (int i = 0; i < 8; i++) turn.Push(voice);
        for (int i = 0; i < 7; i++) turn.Push(new short[800]);
        Assert.False(turn.Finished);
        turn.Push(voice);
        for (int i = 0; i < 20; i++) turn.Push(new short[800]);
        Assert.True(turn.Finished);
        Assert.Equal(33 * 800, turn.Audio().Length);
    }

    [Fact]
    public void LongAudioIsBounded()
    {
        var turn = new Utterance();
        turn.Push(Enumerable.Repeat(short.MaxValue, 400000).ToArray());
        Assert.True(turn.Finished);
        Assert.Equal(20 * Utterance.Rate, turn.Audio().Length);
    }
}
