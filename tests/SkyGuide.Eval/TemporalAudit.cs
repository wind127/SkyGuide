using System.Diagnostics;
using SkyGuide.Core;

namespace SkyGuide.Eval;

internal static class TemporalAudit
{
    private const int W = 1600, H = 900;

    public static void Run(Report report)
    {
        var data = new byte[W * H * 4];
        void Paint(int x, int y, int w, int h, byte b, byte g, byte r)
        {
            for (int row = y; row < y + h; row++)
            for (int col = x; col < x + w; col++)
            {
                int i = (row * W + col) * 4;
                data[i] = b;
                data[i + 1] = g;
                data[i + 2] = r;
            }
        }
        Paint(0, 0, W, H, 246, 246, 246);
        var blank = new FrameSignal(data, W, H);
        var rng = new Random(7204);
        foreach (string kind in new[] { "cursor", "button", "toggle", "color" })
        {
            int hits = 0;
            var time = Stopwatch.StartNew();
            for (int i = 0; i < 100; i++)
            {
                int x = rng.Next(10, W - 130), y = rng.Next(10, H - 70);
                if (kind == "color") Paint(x, y, 86, 36, 240, 84, 23);
                var before = kind == "color" ? new FrameSignal(data, W, H) : blank;
                switch (kind)
                {
                    case "cursor": Paint(x, y, 2, 19, 0, 0, 0); break;
                    case "button": Paint(x, y, 90, 35, 196, 84, 30); break;
                    case "toggle": Paint(x, y, 38, 23, 210, 108, 42); break;
                    case "color": Paint(x, y, 86, 36, 24, 45, 215); break;
                }
                bool changed = new FrameSignal(data, W, H).IsDifferent(before);
                if (changed == (kind != "cursor")) hits++;
                Paint(x, y, 100, 45, 246, 246, 246);
            }
            report.Record("Signal changes", kind, "at least 95/100", $"{hits}/100", hits >= 95, time.Elapsed.TotalMilliseconds);
        }

        var gate = new FrameGate(TimeSpan.FromMilliseconds(175), TimeSpan.FromMilliseconds(320));
        var start = Stopwatch.StartNew();
        int calls = 0;
        var delays = new List<int>();
        for (int i = 0; i < 12; i++)
        {
            var image = ScreenAudit.Render(ScreenAudit.Cases[i], 1);
            for (int repeat = 0; repeat < 12; repeat++)
            {
                var decision = gate.Observe(image.Signal, TimeSpan.FromMilliseconds((i * 12 + repeat) * 230));
                if (decision != FrameDecision.Analyze) continue;
                delays.Add(repeat * 230);
                calls++;
            }
        }
        report.Record("Temporal replay", "12 states × 12 samples", "12 analyses", $"{calls} analyses",
            calls == 12 && delays.Max() <= 460, start.Elapsed.TotalMilliseconds, $"Max simulated gate delay {delays.Max()} ms");

        using var live = new LessonSession();
        live.Start("Export", true);
        var late = new List<Observation>();
        for (int i = 0; i < 100; i++)
        {
            late.Add(live.BeginObservation()!);
            if (i % 3 == 0) live.Ask("Can you explain?");
            if (i % 5 == 0) { live.Pause(); live.Resume(); }
        }
        var last = live.BeginObservation()!;
        var step = new Guide(GuideKind.Step, "File", "Choose the location.");
        int stale = late.OrderBy(_ => rng.Next()).Count(ticket => live.TryCommit(ticket, step));
        report.Record("Temporal replay", "out-of-order completions", "0 stale commits", $"{stale} stale commits",
            stale == 0 && live.TryCommit(last, step), 0);
        report.Note("Signal tests draw 100 deterministic placements per case on a 1600 × 900 buffer. Cursor blinks should be ignored. Color swaps have nearly equal luminance. Replay advances a simulated 230 ms sample clock. Times here measure the whole test, not interactive latency.");
    }
}
