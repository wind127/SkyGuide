using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SkyGuide.Core;
using SkyGuide.Desktop.Platform;

namespace SkyGuide.Eval;

/// <summary>Independent artwork, positive and counterfactual cases. These are rendered toolbars, not real app scores.</summary>
internal static class IconLab
{
    private const int Count = 9;
    private const int Cell = 50;
    private const int Offset = 20;

    public static async Task Run(Report report)
    {
        var library = IconAtlas.ReadLibrary(typeof(IconLab).Assembly, "SkyGuide.Tabler.json");
        foreach (var symbol in library.Concat(IconAtlas.ReadLibrary(typeof(IconAtlas).Assembly, "SkyGuide.Lucide.json")))
        {
            var shape = Geometry.Parse(symbol.Path);
            if (!new Rect(-.1, -.1, 24.2, 24.2).Contains(shape.Bounds))
                throw new InvalidDataException("Unexpected viewbox for " + symbol.Name);
        }
        var random = new Random(51907);
        var router = new CoachRouter();
        if ((await IconAtlas.GetAsync(default)).Count < 100) throw new InvalidOperationException("Incomplete atlas");
        foreach (int scale in new[] { 100, 150, 200 })
        foreach (bool dark in new[] { false, true })
        {
            double dpi = scale / 100d;
            string style = (dark ? "dark-" : "light-") + scale;
            var shuffled = library.OrderBy(_ => random.Next()).ToArray();
            for (int row = 0; row < library.Length; row += Count)
            {
                var icons = shuffled.Skip(row).Take(Count).ToArray();
                var frame = Render(icons, dark, dpi);
                if (row == 0) Visuals.Png(report.Folder, style, frame.Bitmap());

                async Task Test(Pixels input, IconAtlas.Symbol symbol, int? index, string mode)
                {
                    var kind = Enum.Parse<IconKind>(symbol.Kind);
                    var intent = IconIntent.For(kind);
                    var lesson = new Lesson(dark ? "请帮我找" + intent.Chinese + "图标" : "Find the " + intent.English + " icon");
                    string? debug = null;
                    var timer = Stopwatch.StartNew();
                    var scene = await IconReader.ReadAsync(lesson, input, [], [], default, s => debug = s);
                    var answer = (await router.TryLocalAsync(lesson, scene, false, true, default))!;
                    var elapsed = timer.Elapsed.TotalMilliseconds;
                    var mark = answer.Target?.MapTo(new(0, 0, input.Width, input.Height));
                    var expected = index.HasValue ? Cell * index.Value + Offset + Cell / 2 : -1;
                    bool hit = index.HasValue ? mark is { } box && Math.Abs(box.CenterX / dpi - expected) <= 16 &&
                        Math.Abs(box.CenterY / dpi - 44) <= 16 : mark == null;
                    report.Record(mode, style + "/" + symbol.Kind, index.HasValue ? $"x={expected}" : "no point",
                        mark is { } at ? $"point x={at.CenterX / dpi:F1}" : "abstain", hit, elapsed, hit ? null : debug);
                }

                for (int i = 0; i < icons.Length; i++)
                {
                    await Test(frame, icons[i], i, "Toolbar");
                    var absent = shuffled[(row + i + Count) % shuffled.Length];
                    await Test(frame, absent, null, "Absent");
                    var duplicates = icons.ToArray();
                    duplicates[(i + 3) % Count] = icons[i];
                    await Test(Render(duplicates, dark, dpi), icons[i], null, "Duplicate");
                }
            }
        }
        report.Note($"Synthetic Tabler outline toolbars. {library.Length} icons, 100/150/200% scale, light English and dark Chinese. Fixed shuffle, no OCR, model or UI Automation.");
        report.Note("For absent or duplicate symbols a pass requires abstention. Timing covers shape search and routing after warmup.");
        report.Note($"Wrong pointers on positive rows: {report.Samples.Count(s => s.Suite == "Toolbar" && !s.Passed && s.Observed != "abstain")}.");
    }

    private static Pixels Render(IconAtlas.Symbol[] icons, bool dark, double scale)
    {
        const int width = Count * Cell + Offset * 2, height = 88;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            var bg = dark ? Color.FromRgb(25, 37, 61) : Color.FromRgb(245, 247, 249);
            var ink = dark ? Color.FromRgb(220, 232, 247) : Color.FromRgb(45, 61, 83);
            dc.DrawRectangle(new SolidColorBrush(bg), null, new Rect(0, 0, width, height));
            for (int i = 0; i < icons.Length; i++)
            {
                // Render the artist's full 24-unit viewbox, leaving optical padding intact.
                var shape = Geometry.Parse(icons[i].Path);
                var pen = new Pen(new SolidColorBrush(ink), 2)
                {
                    StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round,
                    LineJoin = PenLineJoin.Round
                };
                dc.PushTransform(new TranslateTransform(Offset + i * Cell + Cell / 2 - 12, 32));
                dc.DrawGeometry(null, pen, shape);
                dc.Pop();
            }
        }
        var bitmap = new RenderTargetBitmap((int)(width * scale), (int)(height * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        return Pixels.From(bitmap);
    }
}
