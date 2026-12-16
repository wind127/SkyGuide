using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SkyGuide.Eval;

internal sealed record Pixel(double X, double Y);
internal sealed record Sample(string Suite, string Name, string Expected, string Observed, bool Passed,
    double LatencyMs, string? Detail = null, Pixel? Center = null);

internal sealed class Report(string folder)
{
    public string Folder { get; } = Directory.CreateDirectory(folder).FullName;
    public Dictionary<string, string> Environment { get; } = new();
    public List<Sample> Samples { get; } = [];
    public List<string> Notes { get; } = [];
    public bool Failed { get; set; }

    public void Record(string suite, string name, string expected, string observed, bool pass, double elapsed,
        string? detail = null, Pixel? center = null)
    {
        var row = new Sample(suite, name, expected, observed, pass, Math.Round(elapsed, 2), detail, center);
        Samples.Add(row);
        Console.WriteLine($"{(pass ? " OK " : "MISS")} {suite} / {name}  {observed}  {elapsed:F0} ms");
    }

    public void Note(string note)
    {
        Console.WriteLine(note);
        Notes.Add(note);
    }

    public void Enforce(string suite)
    {
        void Require(string group, int samples, double minimum = 1)
        {
            var rows = Samples.Where(r => r.Suite == group).ToArray();
            if (rows.Length >= samples && rows.Count(r => r.Passed) >= Math.Ceiling(rows.Length * minimum)) return;
            Note($"FAILED release check for {group}. Required at least {samples} rows and {minimum:P0} passes.");
            Failed = true;
        }

        if (suite is "screen" or "all")
        {
            Require("OCR + local", 72, .95);
            Require("Local shortcuts", 24, .90);
        }
        if (suite is "workbench" or "all") Require("Workbench lookup", 32, .90);
        if (suite is "pipeline" or "all") Require("Window pipeline", 5);
        if (suite is "temporal" or "all")
        {
            Require("Signal changes", 4);
            Require("Temporal replay", 2);
        }
        if (suite is "desktop" or "all")
        {
            Require("Desktop checks", 4);
            Require("Practice transitions", 11);
            Require("Practice icons", 1);
            Require("Accessibility", 2);
            Require("Graphics capture", 1);
            Require("Native capture", 1);
        }
        if (suite == "showcase") Require("Showcase", 5);
        if (suite == "web-demo") Require("Web walkthrough", 11);
        if (suite is "icon-lab" or "all")
        {
            Require("Toolbar", 432, .80);
            Require("Absent", 432, .99);
            Require("Duplicate", 432, .99);
        }
        if (suite == "pack-check") Require("Pack lifecycle", 4);
        if (suite == "pack-ranges") Require("Pack lifecycle", 3);
        if (suite == "cache-study")
        {
            Require("Region reuse", 12);
            Require("Without reuse", 12);
            Require("Cache reset", 1);
        }
        if (suite == "voice" || Samples.Any(s => s.Suite == "Windows TTS")) Require("Windows TTS", 1);
        if (suite is "voice" or "all" or "screen" or "questions")
            Note("Recognition accuracy and external model quality are diagnostic metrics. They do not gate a release.");
        Note(Failed ? "Strict checks failed." : "Strict checks passed.");
    }

    public void Save()
    {
        var stats = Samples.GroupBy(s => s.Suite).Select(s =>
        {
            var sorted = s.Select(x => x.LatencyMs).Order().ToArray();
            double Percentile(double q) => sorted[(int)Math.Ceiling(q * sorted.Length) - 1];
            return new { Suite = s.Key, Hits = s.Count(x => x.Passed), Total = s.Count(), P50ms = Percentile(.50), P95ms = Percentile(.95) };
        }).ToArray();

        var json = JsonSerializer.Serialize(new { Environment, stats, Samples, Notes, Failed }, new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        });
        File.WriteAllText(Path.Combine(Folder, "results.json"), json + "\n", new UTF8Encoding(false));
        var md = new StringBuilder("# SkyGuide evaluation\n\n");
        foreach (var (name, value) in Environment) md.AppendLine($"- {name} · {value}");
        md.AppendLine("\n| Suite | Passed | Rate | p50 ms | p95 ms |\n|---|---:|---:|---:|---:|");
        foreach (var s in stats)
        {
            string duration = s.P95ms > 0 ? $"{s.P50ms:F1} | {s.P95ms:F1}" : "— | —";
            string line = $"| {s.Suite} | {s.Hits}/{s.Total} | {100d * s.Hits / s.Total:F1}% | {duration} |";
            md.AppendLine(line);
            Console.WriteLine(line);
        }
        md.AppendLine("\n## Scope\n");
        foreach (var note in Notes) md.AppendLine("- " + note);
        if (Samples.Any(s => !s.Passed))
        {
            md.AppendLine("\n## Misses\n");
            foreach (var s in Samples.Where(s => !s.Passed))
                md.AppendLine($"- {s.Suite} / {s.Name} · expected {s.Expected}, got {s.Observed}");
        }
        File.WriteAllText(Path.Combine(Folder, "summary.md"), md.ToString().ReplaceLineEndings("\n"), new UTF8Encoding(false));
    }
}
