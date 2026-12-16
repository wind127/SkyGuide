using SkyGuide.Core;
using SkyGuide.Desktop.Platform;

namespace SkyGuide.Eval;

internal static class OcrStudy
{
    public static async Task Run(Report report)
    {
        var reader = new ScreenReader();
        var coach = new LocalCoach();
        foreach (var scale in new[] { 1d, 1.25, 1.5 })
        foreach (var test in ScreenAudit.Cases)
        {
            var frame = ScreenAudit.Render(test, scale);
            var start = System.Diagnostics.Stopwatch.StartNew();
            var original = await reader.ReadAsync(frame, default);
            double first = start.Elapsed.TotalMilliseconds;
            foreach (var name in new[] { "original", "scale", "contrast", "both" })
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                var modified = name switch
                {
                    "scale" => OcrContrast.Scale(frame, 1.65),
                    "contrast" => OcrContrast.Normalize(frame, 1),
                    "both" => OcrContrast.Normalize(frame, 1.65),
                    _ => frame
                };
                var labels = name == "original" ? original : await reader.ReadAsync(modified, default);
                var result = await coach.AdviseAsync(new(test.Goal), new(labels), default);
                string id = $"{test.Id} {scale:F2}";
                report.Record(name, id, test.Kind.ToString(), result.Title, ScreenAudit.Correct(test, result),
                    watch.Elapsed.TotalMilliseconds + (name == "original" ? first : 0), string.Join(" | ", labels.Select(l => l.Text)));
                if (name == "original") continue;
                var merged = ControlReader.Merge(labels, original);
                var combined = await coach.AdviseAsync(new(test.Goal), new(merged), default);
                report.Record(name + " merged", id, test.Kind.ToString(), combined.Title, ScreenAudit.Correct(test, combined),
                    watch.Elapsed.TotalMilliseconds + first);
            }
        }
    }
}
