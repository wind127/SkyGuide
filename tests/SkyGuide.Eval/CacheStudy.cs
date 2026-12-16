using System.Diagnostics;
using SkyGuide.Core;
using SkyGuide.Desktop.Platform;

namespace SkyGuide.Eval;

internal static class CacheStudy
{
    public static async Task Run(Report report)
    {
        if (!LocalReader.Installed) throw new InvalidOperationException("Install the PP-OCRv4 pack first.");
        var cached = new LocalReader(null);
        var reference = new LocalReader(null);
        var initial = WorkbenchAudit.Render(1, false, false, false).Item1;
        await Task.Run(() => cached.ReadAsync(initial, default));
        await Task.Run(() => reference.ReadAsync(initial, default));

        async Task<(IReadOnlyList<Label> Labels, double Milliseconds)> Read(LocalReader reader, Pixels image)
        {
            var time = Stopwatch.StartNew();
            var labels = await Task.Run(() => reader.ReadAsync(image, default));
            return (labels, time.Elapsed.TotalMilliseconds);
        }

        for (int i = 1; i <= 12; i++)
        {
            bool dark = i > 6;
            var frame = WorkbenchAudit.Render(1, dark, false, false, 800 + i, i % 9).Item1;
            reference.Forget();
            // Alternate execution order on the same loaded ONNX session.
            var first = await Read(i % 2 == 0 ? cached : reference, frame);
            var second = await Read(i % 2 == 0 ? reference : cached, frame);
            var reuse = i % 2 == 0 ? first : second;
            var baseline = i % 2 == 0 ? second : first;
            bool equal = reuse.Labels.SequenceEqual(baseline.Labels);
            report.Record("Without reuse", $"frame {i}", "fresh inference", $"{baseline.Labels.Count} labels",
                reference.ReusedRegions == 0 && baseline.Labels.Count > 10, baseline.Milliseconds);
            report.Record("Region reuse", $"frame {i}", "identical text and boxes", $"{cached.ReusedRegions} reused",
                equal && (i == 7 || cached.ReusedRegions > 0), reuse.Milliseconds);
        }

        cached.Forget();
        var after = await Read(cached, WorkbenchAudit.Render(1, true, false, false, 812, 3).Item1);
        report.Record("Cache reset", "same input after reset", "0 reused", $"{cached.ReusedRegions} reused",
            cached.ReusedRegions == 0, after.Milliseconds);
        report.Note("Twelve paired reads. The canvas dimension and selection change each time, switching to the dark theme on frame seven. Both paths share the same warmed OCR session. The reference reader discards its last-frame cache before every read. Compare exact output strings, order and bounds.");
    }
}
