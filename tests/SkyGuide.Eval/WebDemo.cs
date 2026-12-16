using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using SkyGuide.Core;
using SkyGuide.Desktop.Platform;
using SkyGuide.Desktop.Views;

namespace SkyGuide.Eval;

/// <summary>Export guided WPF screens and their actual hit regions for the no-capture web walkthrough.</summary>
internal static class WebDemo
{
    public static async Task Run(Report report)
    {
        var steps = new Dictionary<string, object>();
        string path = Directory.CreateDirectory(Path.Combine(report.Folder, "demo")).FullName;
        var art = new Landscape();
        art.Measure(new Size(1440, 900));
        art.Arrange(new Rect(0, 0, 1440, 900));
        Visuals.Png(report.Folder, "landscape", Visuals.Render(art));

        foreach (var exercise in Enum.GetValues<Exercise>())
        {
            var window = new PracticeWindow(exercise) { Width = 726, Height = 520 };
            var coach = new LocalCoach();
            try
            {
                await Visuals.Offscreen(window);
                var lesson = new Lesson(window.Goal);
                var page = window.Page;

                double[] Rect(Button b)
                {
                    if (!b.IsVisible || !b.IsEnabled) throw new InvalidOperationException("Hidden demo control");
                    var top = b.TranslatePoint(default, page);
                    return [Math.Round(top.X / page.ActualWidth, 6), Math.Round(top.Y / page.ActualHeight, 6),
                        Math.Round(b.ActualWidth / page.ActualWidth, 6), Math.Round(b.ActualHeight / page.ActualHeight, 6)];
                }

                async Task Step(string key, params (Button Button, string Label, string Next)[] actions)
                {
                    await Visuals.Layout();
                    var scene = await IconReader.ReadAsync(lesson, window.RenderPractice(), window.ReadLabels(), [], default);
                    var answer = await coach.AdviseAsync(lesson, scene, default);
                    var preview = Visuals.Render(page, 2);
                    var result = Visuals.WithGuide(preview, answer, 2);
                    Visuals.Png(path, key, result);
                    var buttons = actions.Select(a => new { label = a.Label, next = a.Next, rect = Rect(a.Button) }).ToArray();
                    bool pass = buttons.Length == 0 ? answer.Kind == GuideKind.Done && answer.Target == null :
                        answer.Target is { } mark && buttons[0].rect is [var x, var y, var w, var h] &&
                        new Box(x, y, w, h).Contains(mark.CenterX, mark.CenterY);
                    report.Record("Web walkthrough", key, buttons.FirstOrDefault()?.label ?? "Done", answer.Title, pass, 0);
                    steps[key] = new
                    {
                        goal = lesson.Goal, title = answer.Title, detail = answer.Detail, buttons,
                        width = preview.PixelWidth, height = preview.PixelHeight
                    };
                    lesson = lesson with { Previous = answer };
                }

                switch (exercise)
                {
                    case Exercise.Export:
                        await Step("export", (window.ExportButton, "导出", "format"));
                        Visuals.Click(window.ExportButton);
                        await Step("format", (window.Png, "PNG", "confirm"), (window.Jpg, "JPG", "correct"));
                        Visuals.Click(window.Jpg);
                        await Step("correct", (window.Png, "PNG", "confirm"));
                        Visuals.Click(window.Png);
                        await Step("confirm", (window.Save, "导出为 PNG", "exported"), (window.Jpg, "JPG", "correct"));
                        Visuals.Click(window.Save);
                        await Step("exported");
                        break;
                    case Exercise.Theme:
                        await Step("theme", (window.SettingsButton, "设置", "settings"));
                        Visuals.Click(window.SettingsButton);
                        var appearance = window.SettingsBox.Children.OfType<Button>().Single();
                        await Step("settings", (appearance, "外观", "colors"));
                        Visuals.Click(appearance);
                        var dark = window.AppearanceBox.Children.OfType<Button>().Single(b => (string)b.Content == "深色");
                        await Step("colors", (dark, "深色", "dark"));
                        Visuals.Click(dark);
                        await Step("dark");
                        break;
                    case Exercise.Network:
                        await Step("network", (window.Retry, "重试", "online"));
                        Visuals.Click(window.Retry);
                        await Step("online");
                        break;
                }
            }
            finally { window.Close(); }
        }

        var json = JsonSerializer.Serialize(steps, new JsonSerializerOptions
        {
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, WriteIndented = true
        });
        await File.WriteAllTextAsync(Path.Combine(path, "steps.js"),
            "// Generated from SkyGuide's practice windows. See tests/SkyGuide.Eval/WebDemo.cs.\n" +
            "window.skyGuideSteps = " + json.ReplaceLineEndings("\n") + ";\n");
        report.Failed |= report.Samples.Any(s => !s.Passed);
        report.Note("The website replays these captured application states without reading the visitor's screen.");
    }
}
