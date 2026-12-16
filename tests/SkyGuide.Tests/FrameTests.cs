using SkyGuide.Core;

namespace SkyGuide.Tests;

public class FrameTests
{
    private static FrameSignal Signal(int count, byte intensity = 255)
    {
        byte[] pixels = new byte[160 * 96 * 4];
        for (int i = 0; i < count; i++)
            pixels.AsSpan(4 * (i % 8 + i / (8 * 96) * 8 + i / 8 % 96 * 160), 3).Fill(intensity);
        return new(pixels, 160, 96);
    }

    [Fact]
    public void IgnoresNoiseAndBlinkButPicksUpSmallButtons()
    {
        Assert.False(Signal(0).IsDifferent(Signal(2)));
        Assert.False(Signal(0).IsDifferent(Signal(8000, 15)));
        Assert.True(Signal(0).IsDifferent(Signal(8)));
        Assert.Throws<ArgumentException>(() => new FrameSignal([], 45, 40));
    }

    [Fact]
    public void DetectsAnEqualBrightnessColorChangeAcrossFourTiles()
    {
        FrameSignal Switch(byte blue, byte green, byte red)
        {
            byte[] pixels = new byte[160 * 96 * 4];
            for (int y = 7; y <= 8; y++)
            for (int x = 7; x <= 9; x++)
            {
                int i = (y * 160 + x) * 4;
                pixels[i] = blue;
                pixels[i + 1] = green;
                pixels[i + 2] = red;
            }
            return new(pixels, 160, 96);
        }
        Assert.True(Switch(240, 84, 23).IsDifferent(Switch(24, 45, 215)));
    }

    [Fact]
    public void CoalescesBurstAndRateLimits()
    {
        var gate = new FrameGate(TimeSpan.FromMilliseconds(200), TimeSpan.FromSeconds(1));
        FrameDecision Observe(int ms, int n) => gate.Observe(Signal(n), TimeSpan.FromMilliseconds(ms));
        Assert.Equal(FrameDecision.Analyze, Observe(0, 0));
        Assert.Equal(FrameDecision.Ignore, Observe(100, 0));
        Assert.Equal(FrameDecision.Changed, Observe(300, 100));
        Assert.Equal(FrameDecision.Changed, Observe(500, 100));
        Assert.Equal(FrameDecision.Changed, Observe(900, 40));
        Assert.Equal(FrameDecision.Changed, Observe(1000, 40));
        Assert.Equal(FrameDecision.Analyze, Observe(1100, 40));
        Assert.Equal(FrameDecision.Ignore, Observe(5000, 40));
    }
}
