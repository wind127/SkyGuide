using SkyGuide.Core;

namespace SkyGuide.Tests;

public class LocalCoachTests
{
    private static Task<Guide> Run(string question, params string[] visible) =>
        new LocalCoach().AdviseAsync(new(question), new(visible.Select((t, i) =>
            new Label(t, new(.05 + .2 * i, .2, .16, .1))).ToArray()), default);

    [Fact]
    public async Task OfflineQuestionsKeepTheirTopicAndCanReturnToTheLiveGoal()
    {
        var goal = new Lesson("导出图片", "下一步", Previous: new(GuideKind.Step, "选择「导出」", "旧回答"));
        var screen = new Scene([new("导出", new(.1, .2, .25, .1))]);
        Task<Guide> Ask(string q) => new LocalCoach().AdviseAsync(goal with { Question = q }, screen, default);
        Assert.Equal(GuideKind.Step, (await Ask("下一步")).Kind);
        Assert.Contains("原稿", (await Ask("为什么？")).Spoken);
        Assert.Contains("无损", (await Ask("PNG 和 JPG 有什么区别？")).Detail);
        Assert.Contains("Ctrl + Z", (await Ask("撤销的快捷键是什么？")).Title);
        Assert.Equal(GuideKind.Wait, (await Ask("什么是「导出」附近的滤镜？")).Kind);
        Assert.Null((await Ask("解释一下「导出」")).Target);
        Assert.Equal(GuideKind.Diagnose, (await Run("为什么导出 PNG 失败？", "空间不足")).Kind);
        Assert.Contains("Portable Document Format", (await Run("What is PDF?")).Spoken);
        Assert.Contains("Ctrl + S", (await Run("What's the Windows shortcut for Save?")).Title);
    }

    [Fact]
    public async Task AdaptsAnExplicitRouteToNestedMenusAndGoingBack()
    {
        const string route = "工具 → 选项 → 自动换行";
        var root = await Run(route, "工具", "编辑");
        var nested = await Run(route, "工具", "选项");
        var leaf = await Run(route, "自动换行", "选项");
        Assert.StartsWith("1/3", root.Title);
        Assert.StartsWith("2/3", nested.Title);
        Assert.StartsWith("3/3", leaf.Title);
        Assert.Equal(root, await Run(route, "工具", "编辑"));
        Assert.Null((await Run(route, "工具栏", "编辑")).Target);
        Assert.Equal(GuideKind.Review, (await Run("项目 -> 删除", "删除")).Kind);
    }

    [Theory]
    [InlineData("导出 PNG", "文件", "图层")]
    [InlineData("导出 PNG", "导 出", "预览")]
    [InlineData("导出 PNG", "ＰＮＧ", "JPEG")]
    [InlineData("Export PDF", "Export PDF", "PDF")]
    [InlineData("打开深色模式", "设置", "帮助")]
    [InlineData("Turn on dark mode", "Appearance", "Settings")]
    [InlineData("哪里能找到「线条样式」", "线条样式", "线宽")]
    [InlineData("Where is crop?", "裁剪", "复制")]
    [InlineData("查找字体", "字体", "背景")]
    public async Task FindsTheRightLabelAcrossStages(string goal, string target, string other)
    {
        var g = await Run(goal, other, target);
        Assert.Equal(GuideKind.Step, g.Kind);
        Assert.Equal(.25, g.Target!.Value.X);
    }

    [Theory]
    [InlineData("View paste options", "View", "Paste")]
    [InlineData("Check email and account", "New", "Email and accounts")]
    [InlineData("Add a title", "View", "Click to add title")]
    [InlineData("Need some help", "Offline", "Get help")]
    [InlineData("Search for a document", "Items", "Search This PC")]
    [InlineData("Switch to home", "Offline", "Home")]
    [InlineData("Click the accessibility option", "Settings", "Accessibility")]
    public async Task MatchesIntentWithoutConfusingStatusOrGenericVerbs(string goal, string other, string wanted)
    {
        var result = await Run(goal, other, wanted);
        Assert.Equal(GuideKind.Step, result.Kind);
        Assert.Equal(.25, result.Target!.Value.X);
    }

    [Theory]
    [InlineData("排查网络错误", "连接失败", "重试", GuideKind.Diagnose)]
    [InlineData("导出 PNG", "目标位置拒绝访问", "更改位置", GuideKind.Diagnose)]
    [InlineData("Save as", "Disk full", "Choose folder", GuideKind.Diagnose)]
    [InlineData("导出 PNG", "导出成功", "重置", GuideKind.Done)]
    [InlineData("导出 PNG", "导出成功 picture.jpg", "导出", GuideKind.Diagnose)]
    [InlineData("导出 PNG", "导出为 JPG", "PNG", GuideKind.Diagnose)]
    [InlineData("Export as JPG", "Export as PDF", "JPEG", GuideKind.Diagnose)]
    [InlineData("同步", "同步完成", "后台", GuideKind.Done)]
    [InlineData("导出 PNG", "没有相关选项", "更多", GuideKind.Wait)]
    [InlineData("点击「购买」", "确认", "购买", GuideKind.Review)]
    [InlineData("Empty the recycle bin", "Empty", "Recycle Bin", GuideKind.Review)]
    [InlineData("找到「下一步」", "请输入密码", "下一步", GuideKind.Review)]
    [InlineData("找到「设置」", "设置", "设置", GuideKind.Wait)]
    public async Task HandlesErrorsAmbiguityAndRisk(string goal, string text, string option, GuideKind kind)
    {
        var g = await Run(goal, text, option);
        Assert.Equal(kind, g.Kind);
        if (kind == GuideKind.Diagnose) Assert.Equal(.25, g.Target!.Value.X);
        else Assert.Null(g.Target);
    }
}
