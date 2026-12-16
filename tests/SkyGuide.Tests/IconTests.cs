using SkyGuide.Core;

namespace SkyGuide.Tests;

public class IconTests
{
    [Theory]
    [InlineData("帮我找到齿轮图标", IconKind.Settings)]
    [InlineData("请问设置在哪儿？", IconKind.Settings)]
    [InlineData("请打开下载列表", IconKind.Download)]
    [InlineData("新建标签页", IconKind.Tab)]
    [InlineData("如何后退", IconKind.Back)]
    [InlineData("返回上一页", IconKind.Back)]
    [InlineData("播放下一首", IconKind.Next)]
    [InlineData("播放", IconKind.Play)]
    [InlineData("请点一下放大镜", IconKind.Search)]
    [InlineData("下载", IconKind.Download)]
    [InlineData("Please show me the settings button", IconKind.Settings)]
    [InlineData("Can you find the magnifying glass?", IconKind.Search)]
    [InlineData("open a new tab", IconKind.Tab)]
    [InlineData("Where is the download icon?", IconKind.Download)]
    [InlineData("Play previous song", IconKind.Previous)]
    [InlineData("zoom out", IconKind.ZoomOut)]
    [InlineData("click the crop button", IconKind.Crop)]
    [InlineData("where is the undo icon", IconKind.Undo)]
    [InlineData("check weather forecast", IconKind.Weather)]
    [InlineData("帮我找蓝牙设置", IconKind.Bluetooth)]
    [InlineData("找一下画笔工具", IconKind.Brush)]
    [InlineData("Find the lasso tool", IconKind.Lasso)]
    [InlineData("Where's the Wi-Fi icon?", IconKind.Wifi)]
    public void UnderstandsShortLookups(string input, IconKind kind) => Assert.Equal(kind, IconIntent.Read(input)?.Kind);

    [Theory]
    [InlineData("设置 → 导出")]
    [InlineData("不要点下载")]
    [InlineData("打开设置后怎么删除账号？")]
    [InlineData("为什么这里有两个播放按钮")]
    [InlineData("share an account password")]
    [InlineData("Don't click download")]
    [InlineData("Where can I change my email settings?")]
    [InlineData("next")]
    [InlineData("关闭")]
    [InlineData("close tab")]
    public void DoesNotHijackComplexRequests(string text) => Assert.Null(IconIntent.Read(text));

    private static byte[] Plus(int n)
    {
        var ink = new byte[n * n];
        for (int j = 0; j < n; j++)
        for (int i = 0; i < n; i++)
            if (Math.Abs(i - n / 2) <= n / 16 || Math.Abs(j - n / 2) <= n / 16)
                ink[j * n + i] = 255;
        return ink;
    }

    [Theory]
    [InlineData(IconKind.Weather, "2°℃ 晴朗", true)]
    [InlineData(IconKind.Weather, "Cloudy 54°F", true)]
    [InlineData(IconKind.Weather, "CPU 46°C", false)]
    [InlineData(IconKind.Clock, "19:45", true)]
    [InlineData(IconKind.Clock, "32:90", false)]
    [InlineData(IconKind.Battery, "Battery 85%", true)]
    [InlineData(IconKind.Battery, "85%", false)]
    [InlineData(IconKind.Download, "Please click Download", false)]
    [InlineData(IconKind.Download, "Downloads", true)]
    public void OnlyTrustsWellFormedLabels(IconKind kind, string text, bool valid) =>
        Assert.Equal(valid, IconIntent.For(kind).MatchesLabel(text));

    [Theory]
    [InlineData(false, 11)]
    [InlineData(true, 17)]
    [InlineData(false, 31)]
    [InlineData(true, 41)]
    public void FindsTranslatedSymbolsAndRejectsTies(bool dark, int n)
    {
        const int w = 421, h = 237;
        byte bg = dark ? (byte)24 : (byte)230;
        var frame = Enumerable.Repeat(bg, w * h * 4).ToArray();
        var symbol = Plus(n);
        void Paint(int x, int y)
        {
            for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
                if (symbol[j * n + i] != 0)
                    frame.AsSpan(((y + j) * w + i + x) * 4, 3).Fill((byte)(255 - bg));
        }

        var atlas = new[] { IconPattern.Create(IconKind.Add, Plus(25), 25, 25, 25)! };
        Box? Locate() => IconLocator.Choose(IconLocator.Rank(IconKind.Add, frame, w, h, atlas, default))?.MapTo(new(0, 0, w, h));
        Assert.Null(Locate());
        Paint(194, 107);
        var hit = Locate();
        Assert.True(hit?.Contains(194 + n / 2, 107 + n / 2));
        Paint(12, 60);
        Assert.Null(Locate());
    }

    [Fact]
    public void IgnoresAnInsetBadgeWhenLookingForTheStartControl()
    {
        const int w = 320, h = 100, side = 13;
        byte[] pixels = new byte[w * h * 4], ink = new byte[side * side];
        for (int y = 0; y < side; y++)
        for (int x = 0; x < side; x++)
            if (y != side / 2 && x != side / 2) ink[y * side + x] = 255;
        var atlas = new[] { IconPattern.Create(IconKind.Start, ink, side, side, side)! };
        // A negative version of the same mark tightly enclosed inside a bright app tile.
        for (int y = 0; y < side + 4; y++)
        for (int x = 0; x < side + 4; x++)
            if (x < 2 || y < 2 || x >= side + 2 || y >= side + 2 || ink[(y - 2) * side + x - 2] == 0)
                pixels.AsSpan(((y + 36) * w + x + 105) * 4, 3).Fill(255);
        Box? Locate() => IconLocator.Choose(IconLocator.Rank(IconKind.Start, pixels, w, h, atlas, default));
        Assert.Null(Locate());
        for (int y = 0; y < side; y++)
        for (int x = 0; x < side; x++)
            pixels.AsSpan(((y + 40) * w + x + 181) * 4, 3).Fill(ink[y * side + x]);
        Assert.True(Locate()?.MapTo(new(0, 0, w, h)).Contains(187, 46));
    }

    [Fact]
    public void RejectsTruncationAndNearlyIdenticalAlternatives()
    {
        Assert.Null(IconPattern.Create(null, new byte[8], 4, 4, 4));
        Assert.Empty(IconLocator.Rank(IconKind.Search, [], int.MaxValue, 80, [], default));
        Assert.Null(IconLocator.Choose([new(new(0, 0, .1, .1), .90f, .89f, IconKind.Pause, 230)]));
        Assert.Throws<OperationCanceledException>(() =>
            IconLocator.Rank(IconKind.Play, [], 0, 0, [], new CancellationToken(true)));
    }

    [Fact]
    public async Task NeitherModelRouteCanResolveDuplicateIconsByGuessing()
    {
        var scene = new Scene([new("Search", new(.1, .1, .04, .03))], AmbiguousIcon: true);
        var router = new CoachRouter();
        var lesson = new Lesson("Search");
        foreach (var option in new[] { true, false })
        {
            Assert.Equal(GuideKind.Wait, (await router.BeforePointAsync(lesson, scene, option, default))?.Kind);
            Assert.Equal(GuideKind.Wait, (await router.TryLocalAsync(lesson, scene, true, option, default))?.Kind);
        }
        Assert.Null((await router.TryLocalAsync(lesson, scene, false, false, default))!.Target);
    }

    [Fact]
    public async Task IconEvidenceRespectsSafetyAndAppliesOnlyToItsOwnQuestion()
    {
        var ask = new Lesson("设置");
        var at = new Box(.23, .32, .05, .04);
        var scene = new Scene([], Icon: new(IconIntent.Read(ask.Goal)!, at));
        var router = new CoachRouter();
        var local = await router.TryLocalAsync(ask, scene, true, true, default);
        Assert.Equal(at, local?.Target);
        Assert.Null(await router.TryLocalAsync(ask, scene, true, false, default));
        var changed = await router.TryLocalAsync(new("暂停"), scene, false, true, default);
        Assert.Null(changed?.Target);
        foreach (var caption in new[] { "Delete", "验证码", "密码" })
        {
            var check = await router.TryLocalAsync(ask, scene with { Labels = [new(caption, at)] }, true, true, default);
            Assert.Equal(GuideKind.Review, check?.Kind);
            Assert.Null(check?.Target);
        }
    }
}
