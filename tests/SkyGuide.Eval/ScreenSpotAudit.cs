using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SkyGuide.Core;
using SkyGuide.Desktop.Platform;

namespace SkyGuide.Eval;

/// <summary>Static public benchmark. Predictions use pixels and the instruction only. No model, shell or UI Automation.</summary>
internal static partial class ScreenSpotAudit
{
    internal const string IndexHash = "96F494E0B28EEAD9187C67794B02BDE63350B9CB753ACC5FC0384FA77C7182A4";

    internal sealed record Item(
        [property: JsonPropertyName("img_filename")] string File,
        [property: JsonPropertyName("instruction")] string Instruction,
        [property: JsonPropertyName("bbox")] int[] Bounds,
        [property: JsonPropertyName("data_source")] string Source,
        [property: JsonPropertyName("data_type")] string Kind,
        [property: JsonPropertyName("sha256")] string? Digest = null,
        [property: JsonPropertyName("instruction_cn")] string? Chinese = null,
        [property: JsonPropertyName("app")] string? App = null);

    [GeneratedRegex(@"^pc_[0-9a-f-]{36}\.png$")]
    private static partial Regex ImageName();

    internal static bool Development(string file) => file[3] is >= '0' and <= '5';

    public static async Task Run(Report report, string folder, string split, bool inspect)
    {
        if (split is not ("dev" or "test" or "all")) throw new ArgumentException("Use --split dev, test or all.");
        if (inspect && split != "dev") throw new ArgumentException("OCR diagnostics are available only on the development split.");
        byte[] json = await File.ReadAllBytesAsync(Path.Combine(folder, "desktop.json"));
        if (Convert.ToHexString(SHA256.HashData(json)) != IndexHash) throw new InvalidDataException("Unexpected ScreenSpot-v2 index.");
        var all = JsonSerializer.Deserialize<Item[]>(json)!;
        var items = all.Select((item, i) => (item, i)).Where(q => q.item.Source == "windows" &&
            (split == "all" || Development(q.item.File) == (split == "dev"))).ToArray();

        report.Environment["Dataset"] = $"OS-Copilot/ScreenSpot-v2 Windows · {split} · {items.Length} instructions";
        var reader = new LocalReader(null);
        var router = new CoachRouter();
        var results = new List<(string Kind, bool Point, bool Hit)>();
        foreach (var group in items.GroupBy(q => q.item.File))
        {
            if (!ImageName().IsMatch(group.Key)) throw new InvalidDataException("Invalid benchmark image name.");
            var path = Path.Combine(folder, group.Key);
            using var stream = File.OpenRead(path);
            var bitmap = BitmapFrame.Create(stream, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad);
            double scale = Math.Min(1, 1920.0 / Math.Max(bitmap.PixelWidth, bitmap.PixelHeight));
            var frame = Pixels.From(scale == 1 ? bitmap : new TransformedBitmap(bitmap, new ScaleTransform(scale, scale)));
            var watch = Stopwatch.StartNew();
            var labels = await Task.Run(() => reader.ReadAsync(frame, default));
            var size = new Box(0, 0, bitmap.PixelWidth, bitmap.PixelHeight);
            var elapsed = watch.Elapsed.TotalMilliseconds;
            foreach (var (item, i) in group)
            {
                var lesson = new Lesson(item.Instruction);
                string? shapes = null;
                var scene = await IconReader.ReadAsync(lesson, frame, labels, [], default,
                    inspect ? trace => shapes = trace : null);
                var output = (await router.TryLocalAsync(lesson, scene, false, true, default))!;
                var predicted = output.Target?.MapTo(size);
                int[] b = item.Bounds;
                var expected = new Box(b[0], b[1], b[2], b[3]);
                bool hit = predicted is { } p && expected.Contains(p.CenterX, p.CenterY);
                string observed = predicted is { } point ? $"point ({point.CenterX:F0}, {point.CenterY:F0})" : $"abstain ({output.Kind})";
                string? detail = inspect ? $"{item.Instruction} | {output.Title} | {shapes} | {string.Join(", ", labels.Select(l => l.Text))}" : null;
                report.Record("Windows " + item.Kind, $"pc-{i:D3}", "inside annotated box", observed, hit, 0, detail,
                    predicted is { } center ? new(center.CenterX, center.CenterY) : null);
                results.Add((item.Kind, predicted != null, hit));
            }
            report.Record("Public frame OCR", $"pc-{group.First().i:D3}", "readable labels", $"{labels.Count} labels",
                labels.Count > 0, elapsed);
        }

        foreach (string kind in new[] { "text", "icon", "combined" })
        {
            var rows = results.Where(x => kind == "combined" || x.Kind == kind).ToArray();
            int hits = rows.Count(x => x.Hit), pointers = rows.Count(x => x.Point);
            report.Note($"{kind} · {hits}/{rows.Length} correct · {pointers} pointers · {pointers - hits} misses among pointers · {rows.Length - pointers} abstentions.");
        }
        report.Note("All Windows instructions from the selected split count, including risk reviews, unsupported icon requests and abstentions. The predicted center must be inside the original pixel box. OCR timing is per unique screenshot. No access to live applications or accessibility metadata.");
        report.Note("The split groups instructions by screenshot. Development filenames start with pc_0 through pc_5. Held-out filenames start with pc_6 through pc_f. The annotation file is pinned to OS-Copilot/ScreenSpot-v2 revision 5efbb1f1b5463a575f2eb7bc30fe29e49c15f93c.");
    }
}
