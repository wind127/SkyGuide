using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SkyGuide.Core;
using SkyGuide.Desktop.Platform;

namespace SkyGuide.Eval;

/// <summary>A denser stress set, distinct from the three-button development scenes.</summary>
internal static class WorkbenchAudit
{
    private static readonly string[] Tools = ["文件", "编辑", "选择", "插入", "裁剪", "画笔", "颜色", "效果", "滤镜", "图层", "历史", "窗口", "工具", "帮助"];
    private static readonly string[] Side = ["画布尺寸", "图像分辨率", "自动对齐", "显示网格", "颜色校正", "文字样式", "图层蒙版", "阴影效果", "参考线"];
    private static readonly string[] English = ["Canvas size", "Resolution", "Auto align", "Grid lines", "Color balance", "Font weight", "Layer mask", "Shadow", "Guides"];

    public static async Task Run(Report report)
    {
        var reader = new LocalReader(null);
        string readerName = LocalReader.Installed ? LocalReader.EnhancedName : "Windows";
        report.Environment["Workbench reader"] = readerName;
        var coach = new LocalCoach();
        foreach (var (scale, dark, english, left) in new[]
        {
            (1d, false, false, false), (1.25, true, false, true), (1.5, false, true, true), (1d, true, true, false)
        })
        {
            var (image, bounds) = Render(scale, dark, english, left);
            string scene = $"{scale * 100:F0}% {(dark ? "dark" : "light")} {(english ? "en" : "zh")}";
            var clock = Stopwatch.StartNew();
            var labels = await Task.Run(() => reader.ReadAsync(image, default));
            double elapsed = clock.Elapsed.TotalMilliseconds;
            var options = english ? English : Side;
            var queries = new[] { Tools[4], Tools[9], options[1], options[2], options[4], options[6], options[8], "找不到的项目" };
            int hit = 0;
            foreach (var name in queries)
            {
                string ask = english ? $"Find “{name}”" : $"指给我看「{name}」";
                var guide = await coach.AdviseAsync(new(ask), new(labels), default);
                bool exists = bounds.TryGetValue(name, out var box);
                bool match = exists ? guide is { Kind: GuideKind.Step, Target: { } target } &&
                    box.Contains(target.CenterX, target.CenterY) : guide is { Kind: GuideKind.Wait, Target: null };
                if (match) hit++;
                report.Record("Workbench lookup", scene + " " + name, exists ? "target" : "abstain",
                    guide.Title, match, 0, match ? null : string.Join(" | ", labels.Select(l => l.Text)));
                if (name == options[6]) Visuals.Png(report.Folder, "workbench-" + scene.Replace(' ', '-'),
                    Visuals.WithGuide(image.Bitmap(), guide, scale));
            }
            report.Record("Workbench frames", scene, "8/8", $"{hit}/8", hit == 8, elapsed,
                $"Read {labels.Count} labels");
        }
        report.Note("Workbench uses four denser layouts with 14 toolbar controls and 9 sidebar items on both sides, in two themes. Eight queries reuse each frame. Timing is reported per frame only, not per lookup.");
    }

    internal static (Pixels, Dictionary<string, Box>) Render(double scale, bool dark, bool english, bool left,
        int canvasHeight = 800, int selection = 2)
    {
        const int w = 1140, h = 690;
        var all = new Box(0, 0, w, h);
        var answers = new Dictionary<string, Box>();
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            Brush Color(string hex) => (Brush)new BrushConverter().ConvertFromString(hex)!;
            var text = Color(dark ? "#EAEFFB" : "#192D4A");
            var panel = Color(dark ? "#283142" : "#FDFEFF");
            var bg = Color(dark ? "#161F30" : "#E7ECF5");
            var selected = Color(dark ? "#335889" : "#D4E6FF");
            void Write(string value, double x, double y, double font, bool bold = false)
            {
                var ft = new FormattedText(value, System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                    new Typeface(new FontFamily("Segoe UI, Microsoft YaHei UI"), FontStyles.Normal,
                        bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal), font, text, scale);
                dc.DrawText(ft, new Point(x, y - ft.Height / 2));
            }

            dc.DrawRectangle(bg, null, new(0, 0, w, h));
            dc.DrawRectangle(panel, null, new(0, 0, w, 96));
            Write("Skyline    /    Illustration 2026", 22, 24, 16, true);
            Write("100%", w - 84, 23, 14);
            for (int i = 0; i < Tools.Length; i++)
            {
                double x = 20 + 77 * i;
                Write(Tools[i], x, 70, 14);
                answers[Tools[i]] = new Box(x - 8, 51, 56, 38).RelativeTo(all);
            }
            int px = left ? 0 : w - 246;
            dc.DrawRectangle(panel, null, new(px, 100, 246, h - 100));
            Write(english ? "Properties" : "属性面板", px + 24, 137, 19, true);
            var options = english ? English : Side;
            for (int i = 0; i < options.Length; i++)
            {
                int y = 188 + 49 * i;
                var rect = new Box(px + 12, y - 20, 222, 40);
                answers[options[i]] = rect.RelativeTo(all);
                if (i == selection) dc.DrawRoundedRectangle(selected, null, new(rect.X, rect.Y, rect.Width, rect.Height), 7, 7);
                Write(options[i], px + 30, y, i % 2 == 0 ? 15 : 14);
                dc.DrawLine(new Pen(bg, 1), new(px + 23, y + 24), new(px + 223, y + 24));
            }
            double start = left ? 302 : 68;
            dc.DrawRectangle(Color("#91C9FF"), null, new(start, 157, 750, 466));
            dc.DrawEllipse(Color("#F9E4C7"), null, new(start + 565, 277), 66, 66);
            dc.DrawGeometry(Color("#3979C4"), null, Geometry.Parse(FormattableString.Invariant(
                $"M {start},483 L {start + 260},267 {start + 530},463 {start + 750},312 {start + 750},623 {start},623 Z")));
            dc.DrawGeometry(Color("#1C4377"), null, Geometry.Parse(FormattableString.Invariant(
                $"M {start},463 L {start + 320},551 {start + 490},436 {start + 750},567 {start + 750},623 {start},623 Z")));
            Write($"1280 × {canvasHeight} px", start, 654, 12);
        }
        var bitmap = new RenderTargetBitmap((int)(w * scale), (int)(h * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        return (Pixels.From(bitmap), answers);
    }
}
