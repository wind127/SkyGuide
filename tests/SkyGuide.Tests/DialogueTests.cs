using SkyGuide.Core;

namespace SkyGuide.Tests;

public class DialogueTests
{
    [Fact]
    public void RequiresOptInAndMatchingSpokenResponse()
    {
        var d = new Dialogue();
        d.Submitted();
        Assert.False(d.AcceptReply());
        Assert.False(d.Active);
        d.Start();
        Assert.False(d.AcceptReply());
        d.Submitted();
        Assert.True(d.AcceptReply());
        int ticket = d.Ticket;
        Assert.False(d.AcceptReply());
        Assert.True(d.Next(ticket));
        Assert.False(d.Next(ticket));
        Assert.Equal(VoicePhase.Listening, d.Phase);
    }

    [Fact]
    public void StoppingOrInterruptingPreventsUnexpectedMicReopen()
    {
        var d = new Dialogue();
        d.Start();
        d.Submitted();
        d.AcceptReply();
        int old = d.Ticket;
        d.Stop();
        Assert.False(d.Next(old));
        d.Start();
        d.Submitted();
        d.AcceptReply();
        Assert.False(d.Next(old));
        int newer = d.Ticket;
        d.Submitted();
        Assert.False(d.Next(newer));
    }
}
