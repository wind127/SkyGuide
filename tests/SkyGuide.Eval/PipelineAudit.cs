using System.Diagnostics;
using System.Windows.Controls;
using SkyGuide.Core;
using SkyGuide.Desktop.Platform;
using SkyGuide.Desktop.Views;

namespace SkyGuide.Eval;

/// <summary>
/// Unlike practice mode, inference here receives only pixels from Windows Graphics Capture.
/// WPF control bounds are used after prediction, strictly for scoring.
/// </summary>
internal static class PipelineAudit
{
    public static async Task Run(Report report)
    {
        var window = new PracticeWindow(Exercise.Export);
        try
        {
            await Visuals.Offscreen(window);
            var surface = Visuals.SurfaceOf(window);
            // The compositor needs a real client area. Do not activate, type into, or capture any other window.
            Native.SetWindowPos(surface.Handle, 1, 60, 70, 0, 0, 0x11);
            await Visuals.Layout();
            var clock = Stopwatch.StartNew();
            using var stream = new WindowStream(surface.Handle);
            var gate = new FrameGate(TimeSpan.FromMilliseconds(175), TimeSpan.FromMilliseconds(320));
            var reader = new LocalReader(null);
            var router = new CoachRouter();
            var lesson = new Lesson(window.Goal);
            using var safety = new CancellationTokenSource(TimeSpan.FromSeconds(60));

            async Task Observe(string id, Button? change, Button? target, GuideKind kind = GuideKind.Step)
            {
                var time = Stopwatch.StartNew();
                if (change != null) Visuals.Click(change);
                string expected = target == null ? "Done" : (string)target.Content;
                while (time.Elapsed < TimeSpan.FromSeconds(7))
                {
                    await Task.Delay(230, safety.Token);
                    var frame = await stream.ReadAsync(safety.Token);
                    if (frame == null || gate.Observe(frame.Signal, clock.Elapsed) != FrameDecision.Analyze) continue;
                    var labels = await Task.Run(() => reader.ReadAsync(frame, safety.Token), safety.Token);
                    var scene = await IconReader.ReadAsync(lesson, frame, labels, [], safety.Token);
                    var step = (await router.TryLocalAsync(lesson, scene, false, true, safety.Token))!;
                    var annotated = Visuals.WithGuide(frame.Bitmap(), step);
                    double elapsed = time.Elapsed.TotalMilliseconds;

                    if (!surface.TryGetArea(out var outer)) throw new InvalidOperationException("Fixture is unavailable.");
                    var capture = WindowStream.MatchBounds(surface.Handle, outer, frame);
                    bool correct = step.Kind == GuideKind.Done && step.Target == null;
                    if (target != null)
                    {
                        var expectedControl = window.ReadLabels().First(l => l.Text == expected);
                        var answer = expectedControl.Bounds.MapTo(window.ContentArea());
                        var predicted = step.Target?.MapTo(capture);
                        correct = step.Kind == kind && predicted is { } p &&
                            answer.Contains(p.CenterX, p.CenterY) && p.Intersect(answer).Area >= .6 * p.Area;
                    }
                    report.Record("Window pipeline", id, expected, step.Title, correct, elapsed,
                        string.Join(" | ", labels.Select(l => l.Text)));
                    Visuals.Png(report.Folder, "pipeline-" + id, annotated);
                    lesson = lesson with { Previous = step };
                    return;
                }
                report.Record("Window pipeline", id, expected, "no settled frame", false, time.Elapsed.TotalMilliseconds);
            }

            await Observe("01-open", null, window.ExportButton);
            await Observe("02-format", window.ExportButton, window.Png);
            await Observe("03-recovery", window.Jpg, window.Png, GuideKind.Diagnose);
            await Observe("04-confirm", window.Png, window.Save);
            await Observe("05-finish", window.Save, null);
        }
        finally { window.Close(); }
        report.Note("Window pipeline samples the evaluator's own WPF window via Windows Graphics Capture every 230 ms. Inference uses real captured pixels, the frame gate, local OCR and planner, without accessibility labels. Latency includes sample delay, settling, OCR, routing and rendering to a bitmap. It excludes physical display scanout and user reaction time.");
    }
}
