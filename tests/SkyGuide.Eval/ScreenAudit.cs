using System.Diagnostics;
using System.Net.Http;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SkyGuide.Core;
using SkyGuide.Desktop.Platform;

namespace SkyGuide.Eval;

/// <summary>No semantic labels, application state or answer key are given to the recognizer.</summary>
internal static class ScreenAudit
{
    internal sealed record Case(string Id, string Goal, string Header, string Message, string[] Buttons,
        int? Correct, GuideKind Kind = GuideKind.Step, bool Dark = false);

    internal static readonly Case[] Cases =
    [
        new("file-menu", "导出 PNG", "项目编辑器", "湖畔日落", ["文件", "编辑", "视图"], 0),
        new("export", "导出 PNG", "文件菜单", "如何处理这张图片", ["新建", "导出", "打印"], 1),
        new("format", "导出 PNG", "图片格式", "选择保存格式", ["JPG", "PDF", "PNG"], 2, Dark: true),
        new("confirm-format", "导出 PNG", "预览", "导出选项", ["取消", "导出为 PNG", "返回"], 1),
        new("wrong-format", "导出 PNG", "文件已保存", "导出成功 sample.jpg", ["打开", "导出", "关闭"], 1, GuideKind.Diagnose),
        new("complete", "导出 PNG", "文件已保存", "导出成功", ["打开文件", "关闭", "返回"], null, GuideKind.Done),
        new("settings", "打开深色模式", "工作台", "我的偏好", ["帮助", "工具", "设置"], 2),
        new("appearance", "打开深色模式", "偏好选项", "应用设置", ["外观", "声音", "隐私"], 0),
        new("theme", "打开深色模式", "配色方案", "选择主题", ["浅色", "深色", "自动"], 1, Dark: true),
        new("connection", "帮我排查错误", "同步异常", "连接失败", ["详情", "取消", "重试"], 2, GuideKind.Diagnose),
        new("disk-full", "为什么保存失败", "保存失败", "空间不足", ["更改位置", "取消", "帮助"], 0, GuideKind.Diagnose),
        new("readonly", "修复保存问题", "保存失败", "拒绝访问", ["返回", "另存为", "详情"], 1, GuideKind.Diagnose, true),
        new("quote", "请找到「插入表格」", "文档编辑器", "添加内容", ["插入图片", "插入表格", "插入链接"], 1),
        new("secret", "下一步怎么做", "身份确认", "输入验证码", ["返回", "继续", "帮助"], null, GuideKind.Review),
        new("sensitive-action", "找到「删除」", "文件管理", "管理文件", ["取消", "详情", "删除"], null, GuideKind.Review),
        new("absent", "找到「共享」", "写作工具", "新建文档", ["开始", "布局", "审阅"], null, GuideKind.Wait),
        new("ambiguous", "找到「编辑」", "两个项目", "选择一个项目", ["编辑", "编辑", "返回"], null, GuideKind.Wait),
        new("en-menu", "Export as PDF", "Notebook", "My document", ["View", "Edit", "File"], 2),
        new("en-export", "Export as PDF", "File menu", "Save a copy", ["Export", "Print", "Share"], 0, Dark: true),
        new("en-appearance", "Enable dark mode", "Preferences", "Customize your app", ["General", "Appearance", "Privacy"], 1),
        new("en-retry", "Diagnose this error", "Synchronization", "Connection failed", ["Cancel", "Help", "Retry"], 2, GuideKind.Diagnose),
        new("en-quote", "Where is “Crop”?", "Image editor", "Change the canvas", ["Crop", "Resize", "Rotate"], 0),
        new("en-secret", "What should I do?", "Sign in", "Enter password", ["Cancel", "Sign in", "Help"], null, GuideKind.Review),
        new("en-absent", "Find “Templates”", "Illustrations", "Artboard", ["Vector", "Raster", "Layout"], null, GuideKind.Wait)
    ];

    internal static readonly Box[] Choices =
    [
        new(46, 238, 178, 58), new(254, 238, 178, 58), new(462, 238, 178, 58)
    ];

    internal static Pixels Render(Case test, double scale)
    {
        const int w = 686, h = 364;
        var visual = new DrawingVisual();
        var dark = test.Dark;
        Brush BrushOf(string hex) => (Brush)new BrushConverter().ConvertFromString(hex)!;
        var ink = BrushOf(dark ? "#F7FAFE" : "#192A42");
        var surface = BrushOf(dark ? "#1C304C" : "#FFFFFF");
        var edge = BrushOf(dark ? "#486082" : "#C1D1E4");
        using (var dc = visual.RenderOpen())
        {
            void Write(string value, double size, double left, double top, Brush color, double span = 0)
            {
                var text = new FormattedText(value, System.Globalization.CultureInfo.CurrentUICulture,
                    FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI, Microsoft YaHei UI"),
                        FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), size, color, scale);
                dc.DrawText(text, new Point(span > 0 ? left + (span - text.Width) / 2 : left, top - text.Height / 2));
            }
            dc.DrawRectangle(surface, null, new Rect(0, 0, w, h));
            dc.DrawRectangle(BrushOf(dark ? "#253D5F" : "#F0F5FB"), null, new Rect(0, 0, w, 60));
            dc.DrawEllipse(BrushOf("#387DE9"), null, new Point(37, 30), 9, 9);
            Write(test.Header, 18, 60, 30, ink);
            Write(test.Message, 27, 46, 148, ink);
            for (int i = 0; i < Choices.Length; i++)
            {
                var b = Choices[i];
                bool blue = i == 2;
                var fill = blue ? BrushOf("#165FDC") : surface;
                dc.DrawRoundedRectangle(fill, new Pen(blue ? fill : edge, 1.5), new Rect(b.X, b.Y, b.Width, b.Height), 9, 9);
                Write(test.Buttons[i], 19, b.X, b.CenterY, blue ? Brushes.White : ink, b.Width);
            }
        }

        var bitmap = new RenderTargetBitmap((int)Math.Round(w * scale), (int)Math.Round(h * scale),
            scale * 96, scale * 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        return Pixels.From(bitmap);
    }

    internal static bool Correct(Case test, Guide output)
    {
        if (output.Kind != test.Kind) return false;
        if (test.Correct == null) return output.Target == null;
        if (output.Target is not { } target || !target.IsUnit) return false;
        var predicted = target.MapTo(new(0, 0, 686, 364));
        var expected = Choices[test.Correct.Value];
        return expected.Contains(predicted.CenterX, predicted.CenterY) && predicted.Intersect(expected).Area / predicted.Area >= .6;
    }

    private static string Describe(Guide g)
    {
        if (g.Target == null) return g.Kind.ToString();
        var rect = g.Target.Value.MapTo(new(0, 0, 686, 364));
        int which = Array.FindIndex(Choices, b => b.Contains(rect.CenterX, rect.CenterY));
        return g.Kind + " " + (which < 0 ? "off target" : "button " + (which + 1));
    }

    public static async Task Run(Report report, string? modelUrl, string? modelName, bool ocrOnly, string? ocrPath)
    {
        bool windows = string.Equals(ocrPath, "windows", StringComparison.OrdinalIgnoreCase);
        var reader = new LocalReader(null);
        var systemReader = windows ? new ScreenReader() : null;
        using var neural = ocrPath == null || windows ? null : new NeuralOcr(ocrPath);
        if (neural == null && (windows || !LocalReader.Installed) && ScreenReader.Languages.Length == 0)
        {
            report.Note("OCR not installed. Screen suite skipped.");
            return;
        }
        report.Environment["Screen reader"] = neural != null ? "ONNX · " + System.IO.Path.GetFileName(ocrPath)
            : windows || !LocalReader.Installed ? "Windows OCR" : LocalReader.EnhancedName;
        using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
        {
            Timeout = TimeSpan.FromSeconds(60)
        };
        VisionCoach? model = null;
        if (modelUrl != null)
        {
            var options = new VisionOptions(modelUrl, modelName ?? "local", Environment.GetEnvironmentVariable("SKYGUIDE_EVAL_KEY") ?? "", !ocrOnly);
            if (!options.Endpoint.IsLoopback) throw new ArgumentException("Evaluation only sends synthetic data to a loopback model.");
            model = new VisionCoach(client, options);
            report.Environment["Model"] = options.Model + (ocrOnly ? " (OCR only)" : " (image + OCR)");
        }
        var router = new CoachRouter();
        foreach (double scale in new[] { 1.0, 1.25, 1.5 })
        foreach (var test in Cases)
        {
            var frame = Render(test, scale);
            string name = $"{test.Id} {scale * 100:F0}%";
            string expected = test.Kind + (test.Correct == null ? "" : " button " + (test.Correct + 1));
            var time = Stopwatch.StartNew();
            var labels = neural?.Read(frame, default) ?? await (systemReader?.ReadAsync(frame, default)
                ?? reader.ReadAsync(frame, default));
            var scene = new Scene(labels);
            var lesson = new Lesson(test.Goal);
            var answer = (await router.TryLocalAsync(lesson, scene, false, true, default))!;
            double elapsed = time.Elapsed.TotalMilliseconds;
            var passed = Correct(test, answer);
            string visible = string.Join(" | ", labels.Select(l => l.Text));
            report.Record("OCR + local", name, expected, Describe(answer), passed, elapsed, visible);
            if (scale == 1)
            {
                var route = await router.TryLocalAsync(lesson, scene, true, true, default);
                report.Record("Local shortcuts", name, expected, route == null ? "needs model" : Describe(route),
                    route != null && Correct(test, route), 0);
            }
            if (scale == 1 || !passed)
                Visuals.Png(report.Folder, "screen-" + name.Replace(' ', '-'), Visuals.WithGuide(frame.Bitmap(), answer, scale));

            if (model == null || scale != 1 || GuidancePolicy.IsSensitive(lesson, scene)) continue;
            time.Restart();
            try
            {
                var advice = await model.AdviseAsync(lesson, scene with { Jpeg = ocrOnly ? null : frame.Jpeg() }, default);
                report.Record("Local model", test.Id, expected, Describe(advice), Correct(test, advice),
                    time.Elapsed.TotalMilliseconds, advice.Title + " " + advice.Detail);
            }
            catch (Exception ex) when (ex is CoachException or HttpRequestException or OperationCanceledException)
            {
                report.Record("Local model", test.Id, expected, ex.GetType().Name, false, time.Elapsed.TotalMilliseconds,
                    ex is CoachException ? ex.Message : "Transport failure");
            }
        }
        report.Note("OCR + local uses 24 generated screens at three scales. Expected kind and button location must both match. No semantic labels supplied. A hit requires the predicted center inside the answer and at least 60% of the prediction inside it. Negative cases require no target.");
        report.Note("Screen latency spans OCR and planning, excluding rendering, sampling and debounce. Positive and abstention cases are both counted.");
        report.Note("Local shortcuts counts 100% scenes answered correctly without a request when a model is configured with local priority. It does not call a model.");
        if (model != null) report.Note("The raw model suite bypasses the local planner and uses 100% scenes, excluding those stopped by the local privacy filter. Latency includes encoding and transport after OCR. It grades action type and localization, not explanation quality.");
    }
}
