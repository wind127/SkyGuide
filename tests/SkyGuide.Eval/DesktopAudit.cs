using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using SkyGuide.Core;
using SkyGuide.Desktop;
using SkyGuide.Desktop.Platform;
using SkyGuide.Desktop.Views;

namespace SkyGuide.Eval;

internal static class DesktopAudit
{
    public static async Task Run(Report report)
    {
        var main = new MainWindow();
        try
        {
            await Visuals.Offscreen(main);
            Visuals.Png(report.Folder, "home", Visuals.Render((FrameworkElement)main.Content, 1.5));
            bool idle = main.Setup.IsVisible && !main.Coaching.IsVisible && !main.Settings.IsVisible && !main.GoalMic.IsPressed;
            report.Record("Desktop checks", "idle launch", "idle", idle.ToString(), idle, 0);
            Visuals.Click(main.ConfigButton);
            await Visuals.Layout();
            Visuals.Png(report.Folder, "settings", Visuals.Render((FrameworkElement)main.Content, 1.5));
            main.Settings.EngineChoice.SelectedIndex = 1;
            await Visuals.Layout();
            Visuals.Png(report.Folder, "grounder", Visuals.Render((FrameworkElement)main.Content, 1.5));
            bool localPack = main.Settings.InstallGrounder.IsVisible && !main.Settings.Secret.IsVisible;
            report.Record("Desktop checks", "opt-in local vision", "no key", localPack.ToString(), localPack, 0);
            main.Settings.EngineChoice.SelectedIndex = 3;
            await Visuals.Layout();
            Visuals.Png(report.Folder, "endpoint", Visuals.Render((FrameworkElement)main.Content, 1.5));
            var address = main.Settings.Address;
            main.Settings.Secret.Password = "test-value";
            address.Text = "http://127.0.0.1:8090/v1/chat/completions";
            bool reset = main.Settings.Secret.Password.Length == 0;
            report.Record("Desktop checks", "clear secret on host change", "clear", reset.ToString(), reset, 0);
        }
        finally { main.Close(); }

        foreach (Exercise lesson in Enum.GetValues<Exercise>()) await RunLesson(report, lesson);
        if (report.Samples.Any(x => !x.Passed && x.Suite is "Desktop checks" or "Practice transitions")) report.Failed = true;
        report.Note("Practice transitions use real WPF controls and SkyGuide's live dispatcher loop. The practice reader uses visible control text and bounds. No mouse/keyboard events are sent to other software.");
    }

    private static async Task RunLesson(Report report, Exercise exercise)
    {
        var window = new PracticeWindow(exercise);
        var overlay = new Overlay();
        try
        {
            await Visuals.Offscreen(window);
            var surface = Visuals.SurfaceOf(window) with { Kind = SurfaceKind.Practice };
            using var live = new LiveLesson(surface, window, new(), window.Goal);
            var updates = new List<Guide>();
            bool marked = false, project = true;
            live.Result += guide => updates.Add(guide);
            live.Mark += (area, guide) =>
            {
                marked = guide?.Target != null;
                if (project && guide?.Target != null) overlay.Present(area, guide, null, false);
                else overlay.Clear();
            };
            live.Paused += why => { if (why.Length > 0) Console.WriteLine("Pause: " + why); };

            async Task Check(string expected, Action change, string frame, GuideKind? required = null)
            {
                int before = updates.Count;
                var timer = Stopwatch.StartNew();
                change();
                while (before == updates.Count && timer.ElapsedMilliseconds < 5000) await Task.Delay(12);
                var latency = timer.Elapsed.TotalMilliseconds;
                var actual = before < updates.Count ? updates[^1] : null;
                var target = window.ReadLabels().FirstOrDefault(l => l.Text == expected);
                bool atTarget = target != null && actual?.Target == target.Bounds;
                if (exercise == Exercise.Theme && expected == "设置")
                {
                    var gear = window.SettingsButton;
                    var p = gear.TranslatePoint(default, window.Page);
                    var box = new Box(p.X, p.Y, gear.ActualWidth, gear.ActualHeight)
                        .RelativeTo(new(0, 0, window.Page.ActualWidth, window.Page.ActualHeight));
                    atTarget = target == null && actual?.Target is { } mark && box.Contains(mark.CenterX, mark.CenterY);
                    report.Record("Practice icons", "unlabeled gear", "inside gear", actual?.Title ?? "(timeout)", atTarget, latency);
                }
                bool correct = actual != null && (required == null || actual.Kind == required) &&
                    (expected == "done" ? actual.Kind == GuideKind.Done && !marked
                    : atTarget && marked);
                report.Record("Practice transitions", exercise + " " + frame, expected, actual?.Title ?? "(timeout)", correct, latency);
                if (actual != null) Visuals.Png(report.Folder, $"{exercise}-{frame}", Visuals.WithGuide(window.RenderPractice().Bitmap(), actual));
            }

            switch (exercise)
            {
                case Exercise.Export:
                    await Check("导出", live.Start, "01");
                    var handle = new WindowInteropHelper(overlay).Handle;
                    var styles = Native.GetWindowLong(handle, -20);
                    bool flags = (styles & 0x080800A0) == 0x080800A0 && !overlay.ShowActivated && !overlay.IsHitTestVisible;
                    report.Record("Desktop checks", "native pass-through overlay", "transparent + layered + noactivate + tool", $"0x{styles:X}", flags, 0);
                    // WPF/DWM may suppress off-screen rendering. Keep only this test fixture inside the
                    // compositor at the bottom of the Z order, without taking focus or capturing the desktop.
                    project = false;
                    overlay.Clear();
                    Native.SetWindowPos(surface.Handle, 1, 60, 70, 0, 0, 0x11);
                    await Task.Delay(250);
                    if (surface.TryGetArea(out var area))
                    {
                        var clock = Stopwatch.StartNew();
                        var controls = await ControlReader.ReadAsync(surface with { Kind = SurfaceKind.Window }, area, default);
                        report.Record("Accessibility", "selected HWND", "设置 + 导出", string.Join(" ", controls.Select(l => l.Text)),
                            controls.Any(l => l.Text == "设置") && controls.Any(l => l.Text == "导出"), clock.Elapsed.TotalMilliseconds);
                        clock.Restart();
                        try
                        {
                            using var stream = new WindowStream(surface.Handle);
                            Pixels? pixels = null;
                            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(7));
                            for (int i = 0; i < 20; i++)
                            {
                                await Task.Delay(100);
                                pixels = await stream.ReadAsync(timeout.Token);
                                if (pixels != null && i > 3) break;
                            }
                            if (pixels == null) throw new TimeoutException();
                            var read = await new LocalReader(null).ReadAsync(pixels, default);
                            Visuals.Png(report.Folder, "wgc", pixels.Bitmap());
                            var text = string.Join(" ", read.Select(l => l.Text));
                            report.Record("Graphics capture", "WGC → OCR", "导出", text, text.Contains("导出"), clock.Elapsed.TotalMilliseconds);
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine(ex);
                            report.Record("Graphics capture", "WGC → OCR", "导出", ex.GetType().Name, false, clock.Elapsed.TotalMilliseconds);
                        }
                        clock.Restart();
                        var warm = await ControlReader.ReadAsync(surface with { Kind = SurfaceKind.Window }, area, default);
                        report.Record("Accessibility", "second sample", "设置 + 导出", string.Join(" ", warm.Select(l => l.Text)),
                            warm.Any(l => l.Text == "设置") && warm.Any(l => l.Text == "导出"), clock.Elapsed.TotalMilliseconds);
                        clock.Restart();
                        try
                        {
                            var image = await Capture.ReadAsync(surface, area, default);
                            var labels = await new LocalReader(null).ReadAsync(image, default);
                            Visuals.Png(report.Folder, "native", image.Bitmap());
                            var seen = string.Join(" ", labels.Select(x => x.Text));
                            report.Record("Native capture", "PrintWindow → OCR", "导出", seen, seen.Contains("导出"), clock.Elapsed.TotalMilliseconds);
                        }
                        catch (Exception ex)
                        {
                            report.Record("Native capture", "PrintWindow → OCR", "导出", ex.GetType().Name, false, clock.Elapsed.TotalMilliseconds);
                        }
                    }
                    Native.SetWindowPos(surface.Handle, 1, -21000, -20000, 0, 0, 0x11);
                    project = true;
                    live.Pause();
                    var count = updates.Count;
                    Visuals.Click(window.ExportButton);
                    await Task.Delay(500);
                    bool paused = !marked && updates.Count == count && !overlay.IsVisible;
                    report.Record("Desktop checks", "pause across screen change", "no new result", paused.ToString(), paused, 500);
                    await Check("PNG", live.Resume, "02");
                    await Check("PNG", () => Visuals.Click(window.Jpg), "03-correction", GuideKind.Diagnose);
                    await Check("导出为 PNG", () => Visuals.Click(window.Png), "04");
                    await Check("done", () => Visuals.Click(window.Save), "05");
                    break;
                case Exercise.Network:
                    await Check("重试", live.Start, "01");
                    await Check("done", () => Visuals.Click(window.Retry), "02");
                    break;
                case Exercise.Theme:
                    await Check("设置", live.Start, "01");
                    await Check("外观", () => Visuals.Click(window.SettingsButton), "02");
                    await Check("深色", () => Visuals.Click(FindButton(window.SettingsBox, "外观")), "03");
                    await Check("done", () => Visuals.Click(FindButton(window.AppearanceBox, "深色")), "04");
                    break;
            }
        }
        finally
        {
            overlay.Close();
            window.Close();
        }
    }

    private static Button FindButton(Panel root, string content) => root.Children.OfType<Button>().Single(b => (string)b.Content == content);
}
