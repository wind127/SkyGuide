using SkyGuide.Core;

namespace SkyGuide.Tests;

public class CaptionTests
{
    private const int Width = 640, Height = 220;
    private readonly byte[] _frame = new byte[Width * Height * 4];

    private void Row(int x, int y, int size, int spacing, bool dark, bool includeClose)
    {
        byte bg = dark ? (byte)30 : (byte)240;
        void Draw(int a, int b, byte v) => _frame.AsSpan((b * Width + a) * 4, 3).Fill(v);
        for (int b = y - size; b < y + 2 * size; b++)
        for (int a = x - size; a < x + 2 * spacing + size * 2; a++) Draw(a, b, bg);
        byte ink = (byte)(255 - bg);
        for (int i = 0; i < size; i++)
        {
            Draw(x + i, y + size / 2, ink);
            Draw(x + spacing + i, y, ink);
            Draw(x + spacing + i, y + size - 1, ink);
            Draw(x + spacing, y + i, ink);
            Draw(x + spacing + size - 1, y + i, ink);
            if (!includeClose) continue;
            Draw(x + 2 * spacing + i, y + i, ink);
            Draw(x + 2 * spacing + i, y + size - 1 - i, ink);
        }
    }

    private IReadOnlyList<Label> Read(string query) => CaptionButtons.Enrich(new(query), [], _frame, Width, Height);

    [Theory]
    [InlineData(8, 37, false)]
    [InlineData(10, 46, true)]
    [InlineData(15, 70, false)]
    [InlineData(20, 93, true)]
    public async Task LocatesOnlyValidatedCaptionGroups(int size, int spacing, bool dark)
    {
        Row(200, 34, size, spacing, dark, true);
        int index = 0;
        foreach (string q in new[] { "Minimize this window", "最大化窗口", "Close the window" })
        {
            var labels = Read(q);
            var step = await new LocalCoach().AdviseAsync(new(q), new(labels), default);
            var mark = step.Target?.MapTo(new(0, 0, Width, Height));
            Assert.True(mark?.Contains(200 + spacing * index + size / 2, 34 + size / 2));
            index++;
        }
        Assert.Empty(Read("Close the tab"));
        Row(70, 145, size, spacing, dark, true);
        Assert.Empty(Read("Minimize"));
    }

    [Fact]
    public void TruncatedBarRequiresAnActualNeighborAndOnlyExposesTheVisibleDash()
    {
        Row(230, 15, 12, 50, false, true);
        byte[] Crop(int width) => Enumerable.Range(0, Height)
            .SelectMany(y => _frame.Skip(y * Width * 4).Take(width * 4)).ToArray();
        var partial = Crop(285);
        var match = Assert.Single(CaptionButtons.Enrich(new("帮我找最小化按钮"), [], partial, 285, Height));
        Assert.True(match.Bounds.MapTo(new(0, 0, 285, Height)).Contains(236, 21));
        Assert.Empty(CaptionButtons.Enrich(new("最大化"), [], partial, 285, Height));
        Assert.Empty(CaptionButtons.Enrich(new("最小化"), [], Crop(275), 275, Height));
        Assert.Empty(CaptionButtons.Enrich(new("最小化"), [], Crop(281), 281, Height));
    }

    [Fact]
    public void NeverInfersFromTheCornerAlone()
    {
        Assert.Empty(Read("最小化"));
        Row(300, 20, 10, 46, false, false);
        Assert.Empty(Read("最小化"));
        Assert.Empty(CaptionButtons.Enrich(new("最小化"), [], [], 900, 600));
    }
}
