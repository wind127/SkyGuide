using SkyGuide.Core;

namespace SkyGuide.Tests;

public class GeometryTests
{
    [Fact]
    public void MovesTheAssistantOnlyWhenItBlocksAClick()
    {
        var area = new Box(-1920, 0, 1920, 1040);
        var panel = new Box(-486, 30, 462, 400);
        var target = new Box(-140, 88, 85, 44);
        var moved = PanelPlacement.MoveAside(panel, target, area);
        Assert.Equal(0, moved.Intersect(target).Area);
        Assert.True(moved.RelativeTo(area).IsUnit);
        Assert.Equal(moved, PanelPlacement.MoveAside(moved, target, area));
        Assert.Equal(panel, PanelPlacement.MoveAside(panel, target, new(-500, 30, 440, 300)));
    }

    [Fact]
    public void NarrowWorkAreaStillAllowsVerticalEscape()
    {
        var area = new Box(-480, 0, 480, 960);
        var panel = new Box(-470, 10, 462, 400);
        var target = new Box(-200, 100, 40, 60);
        var moved = PanelPlacement.MoveAside(panel, target, area);
        Assert.True(moved.RelativeTo(area).IsUnit);
        Assert.Equal(0, moved.Intersect(target).Area);
    }

    [Theory]
    [InlineData(-1920, -200, 1.25)]
    [InlineData(1920, 0, 1)]
    [InlineData(200, 50, 1.75)]
    [InlineData(0, -2160, 2)]
    public void NormalizeBeforeChangingDpi(int left, int top, double scale)
    {
        var screen = new Box(left, top, 1920, 1080);
        var physical = new Box(left + 120, top + 480, 300, 50);
        var logical = physical.RelativeTo(screen).MapTo(new(0, 0, screen.Width / scale, screen.Height / scale));
        Assert.Equal(120 / scale, logical.X, 5);
        Assert.Equal(480 / scale, logical.Y, 5);
        Assert.Equal(300 / scale, logical.Width, 5);
        Assert.Equal(50 / scale, logical.Height, 5);
    }

    [Fact]
    public void AllEdgesAndCornersKeepTheLabelOffTheTarget()
    {
        for (var x = 0; x <= 90; x += 5)
        for (var y = 0; y <= 96; y += 4)
        {
            var mark = Annotation.Place(new(x / 100d, y / 100d, .1, .04), 960, 540, 220, 48)!;
            var label = Assert.IsType<Box>(mark.Label);
            Assert.True(label.RelativeTo(new(0, 0, 960, 540)).IsUnit);
            Assert.Equal(0, mark.Outline.Intersect(label).Area);
            Assert.True(mark.Outline.Contains(mark.Tip.X, mark.Tip.Y));
            Assert.True(label.Contains(mark.Tail.X, mark.Tail.Y));
        }
    }

    [Fact]
    public void MovesAwayFromPanelAndOmitsLabelIfTooTight()
    {
        Box target = new(.4, .5, .1, .08);
        var panel = new Box(0, 340, 1000, 260);
        var mark = Annotation.Place(target, 1000, 600, 240, 44, panel)!;
        Assert.True(mark.Label!.Value.Bottom < mark.Outline.Y);
        Assert.Null(Annotation.Place(target, 110, 90, 200, 55)!.Label);
        Assert.Null(Annotation.Place(new(double.NaN, 0, .1, .3), 640, 480, 80, 20));
    }
}
