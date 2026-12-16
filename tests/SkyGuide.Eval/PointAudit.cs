using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SkyGuide.Core;
using SkyGuide.Desktop.Platform;
using Item = SkyGuide.Eval.ScreenSpotAudit.Item;

namespace SkyGuide.Eval;

/// <summary>Paired public icon comparisons. Verify the bytes before asking even a local server.</summary>
internal static class PointAudit
{
    private const string ProHash = "5F0AEBEFF9D4BA4E54D7B8B9A0434CAEBF41982D3A1A0E3FC40E72894AECAB6C";
    private const string ImageHash = "830A7AA4B234EB841C4F87C5EB96369DD51BAF30FA7BD3B15A170592E2D740B0";
    private sealed record Prediction(Box? At, string Status, double Ms, bool Called);
    private sealed record Checkpoint(string Key, Prediction Result);
    private sealed record Case(string Name, Item Item, string Digest);
    private const string QwenRepo = "https://huggingface.co/Qwen/Qwen3-VL-2B-Instruct-GGUF/resolve/52d6c8ffea26cc873ac5ad116f8631268d7eb503/";
    private static readonly GrounderPack.ModelFiles Qwen = new("Qwen3-VL-2B-Instruct",
        new("Qwen3VL-2B-Instruct-Q4_K_M.gguf", QwenRepo + "Qwen3VL-2B-Instruct-Q4_K_M.gguf", 1107409952,
            "089D75C52F4B7FFC56BA998FFC50AAE89FCAFC755F9E7208AACCA281DCA6C2AE"),
        new("mmproj-Qwen3VL-2B-Instruct-Q8_0.gguf", QwenRepo + "mmproj-Qwen3VL-2B-Instruct-Q8_0.gguf", 445053216,
            "F9A68FABBA69C3B81E153367B2C7521030B0FA8BB0DE400C9599C8E6725F9C82"));

    private static async Task<Case[]> Load(string dir, string split, bool pro)
    {
        if (split == "apps")
        {
            var index = await File.ReadAllBytesAsync(Path.Combine(dir, "apps.json"));
            var apps = JsonSerializer.Deserialize<Item[]>(index)!;
            var counts = new Dictionary<string, int> { ["quill"] = 12, ["toast"] = 12, ["photoswipe"] = 4 };
            if (apps.Length != counts.Values.Sum() ||
                counts.Any(p => apps.Count(r => r.App == p.Key) != p.Value) ||
                apps.Any(r => r.File != r.App + ".png" || r.Digest?.Length != 64 || r.Kind != "icon" ||
                    r.Bounds.Length != 4 || r.Bounds.Any(n => n < 0) || r.Bounds[2] == 0 || r.Bounds[3] == 0) ||
                apps.DistinctBy(r => (r.App, r.Instruction)).Count() != apps.Length)
                throw new InvalidDataException("Rebuild the 28 local editor cases using tools/capture-editors.cjs.");
            return apps.Select((r, id) => new Case($"app-{id:D3}", r, r.Digest!.ToUpperInvariant())).ToArray();
        }
        var data = await File.ReadAllBytesAsync(Path.Combine(dir, pro ? "pro.json" : "desktop.json"));
        if (Convert.ToHexString(SHA256.HashData(data)) != (pro ? ProHash : ScreenSpotAudit.IndexHash))
            throw new InvalidDataException("Annotation file changed.");
        var rows = JsonSerializer.Deserialize<Item[]>(data)!;
        Dictionary<string, string> digests = [];
        if (!pro)
        {
            using var combined = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            foreach (var name in rows.Where(r => r.Source == "windows").Select(r => r.File).Distinct().Order(StringComparer.Ordinal))
            {
                using var file = File.OpenRead(Path.Combine(dir, name));
                var hash = await SHA256.HashDataAsync(file);
                combined.AppendData(hash);
                digests[name] = Convert.ToHexString(hash);
            }
            if (Convert.ToHexString(combined.GetHashAndReset()) != ImageHash)
                throw new InvalidDataException("Expected all 131 pinned Windows screenshots. Run tools/fetch_screenspot.py.");
        }
        return rows.Select((r, id) => (r, id)).Where(pair => pair.r.Source == "windows" && pair.r.Kind == "icon" &&
            (pro || (split == "dev") == ScreenSpotAudit.Development(pair.r.File)))
            .Select(pair => new Case((pro ? "pro-" : "pc-") + pair.id.ToString("D3"), pair.r,
                pro ? pair.r.Digest!.ToUpperInvariant() : digests[pair.r.File])).ToArray();
    }

    public static async Task Run(Report report, string? folder, string split, string? endpoint, string? model,
        bool hybridOnly, bool resume, bool inspect, string? provider, string modelFolder, string resolution)
    {
        if (split is not ("dev" or "test" or "pro" or "pro-zh" or "apps") || inspect && split != "dev")
            throw new ArgumentException("Use dev, test, pro, pro-zh or apps. --inspect is for dev only.");
        if (split == "apps" && endpoint != null)
            throw new ArgumentException("Local app fixtures can use only a verified managed worker.");
        if (endpoint == null != (model == null) || provider != null && endpoint != null ||
            endpoint == null && provider == null && (hybridOnly || resume))
            throw new ArgumentException("Pass both --model-url and --model-name to run local model comparisons.");
        var pro = split.StartsWith("pro", StringComparison.Ordinal);
        folder ??= split == "apps" ? ".local/editors/frames" : pro ? ".local/screenspot-pro" : ".local/screenspot";
        var cases = await Load(folder, split, pro);
        var files = provider switch
        {
            "owl" => GrounderPack.Default, "qwen" => Qwen, null => null,
            _ => throw new ArgumentException("Use --provider owl or qwen.")
        };
        var (min, max) = resolution switch
        {
            "standard" => (128, 384), "compact" => (128, 256), "balanced" => (256, 640),
            "detail" => (1024, 1280), "large" => (1536, 2304),
            _ => throw new ArgumentException("Use --resolution standard, compact, balanced, detail or large.")
        };
        using var client = new HttpClient(new HttpClientHandler
            { AllowAutoRedirect = false, UseCookies = false, UseProxy = false }) { Timeout = TimeSpan.FromSeconds(150) };
        LocalGrounder? worker = null;
        try
        {
            PointCoach? coach = null;
            if (files != null)
            {
                model = files.Alias + $" · Q4_K_M / Q8_0 · llama.cpp b13361 CPU · {min}-{max}";
                var watch = Stopwatch.StartNew();
                worker = new LocalGrounder(modelFolder, files, min, max);
                if (!hybridOnly)
                {
                    coach = await worker.WarmUpAsync();
                    report.Environment["Verified worker startup"] = $"{watch.Elapsed.TotalSeconds:F2} s";
                    Console.WriteLine($"Started {model} ({watch.Elapsed.TotalSeconds:F2} s)");
                }
            }
            else if (endpoint != null)
                coach = new PointCoach(client, new VisionOptions(endpoint, model!,
                    Environment.GetEnvironmentVariable("SKYGUIDE_EVAL_KEY") ?? "", true, false, pointOnly: true));
            await Measure(report, cases, folder, split, pro, model, coach, hybridOnly ? worker : null, hybridOnly, resume, inspect);
        }
        finally
        {
            if (worker != null)
            {
                worker.Dispose();
                await worker.Cleanup;
            }
        }
    }

    private static async Task Measure(Report report, Case[] cases, string folder, string split, bool pro, string? model,
        PointCoach? coach, LocalGrounder? lazy, bool hybridOnly, bool resume, bool inspect)
    {
        var reader = new LocalReader(null);
        var router = new CoachRouter();
        string source = split == "apps" ? "Quill, TOAST UI Editor, PhotoSwipe" :
            pro ? "ScreenSpot-Pro Windows" : "ScreenSpot-v2 Windows";
        report.Environment["Dataset"] = $"{source} · {split} · {cases.Length} icons";
        report.Environment["Point model"] = model == null ? "off" : $"{model} · {PointCoach.Protocol} · loopback only";
        report.Environment["Mode"] = model == null ? "local" : hybridOnly ? "hybrid only" : "paired";
        string progressPath = Path.Combine(report.Folder, "predictions.jsonl");
        string keyPrefix = $"{model}|{PointCoach.Protocol}|{split}|{(hybridOnly ? "hybrid" : "paired")}|";
        var cache = resume && File.Exists(progressPath)
            ? File.ReadLines(progressPath).Select(line => JsonSerializer.Deserialize<Checkpoint>(line)!)
                .ToDictionary(c => c.Key, c => c.Result) : [];
        if (!resume && model != null && File.Exists(progressPath))
            throw new IOException("Use a new output folder or --resume for a stopped run.");
        if (cache.Keys.Any(k => !k.StartsWith(keyPrefix, StringComparison.Ordinal)))
            throw new InvalidDataException("Resume requires the same model, prompt, mode and split.");
        int reused = 0, localOnly = 0, attempted = 0;
        List<double> calls = [];
        foreach (var test in cases)
        {
            var item = test.Item;
            byte[] input = await File.ReadAllBytesAsync(Path.Combine(folder, item.File));
            if (Convert.ToHexString(SHA256.HashData(input)) != test.Digest)
                throw new InvalidDataException($"Unexpected image at {test.Name}.");
            using var stream = new MemoryStream(input);
            var bitmap = BitmapFrame.Create(stream, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad);
            var original = new Box(0, 0, bitmap.PixelWidth, bitmap.PixelHeight);
            double scale = Math.Min(1, 1920.0 / Math.Max(bitmap.PixelWidth, bitmap.PixelHeight));
            var frame = Pixels.From(scale == 1 ? bitmap : new TransformedBitmap(bitmap, new ScaleTransform(scale, scale)));
            var request = split == "pro-zh" ? item.Chinese : item.Instruction;
            if (string.IsNullOrWhiteSpace(request)) throw new InvalidDataException("Missing original instruction");
            var lesson = new Lesson(request);
            reader.Forget();
            var watch = Stopwatch.StartNew();
            var labels = await Task.Run(() => reader.ReadAsync(frame, default));
            double readMs = watch.Elapsed.TotalMilliseconds;
            string? debug = null;
            var scene = await IconReader.ReadAsync(lesson, frame, labels, [], default, inspect ? s => debug = s : null);
            var local = (await router.TryLocalAsync(lesson, scene, false, true, default))!;
            var offline = new Prediction(local.Target, local.Kind.ToString(), watch.Elapsed.TotalMilliseconds, false);
            var shortcut = model == null ? null : await router.BeforePointAsync(lesson, scene, true, default);
            double shortcutMs = watch.Elapsed.TotalMilliseconds;
            // Export overlays only for the project-authored documents, never public benchmark images.
            if (split == "apps" && local.Target != null)
                Visuals.Png(report.Folder, test.Name + "-local", Visuals.WithGuide(frame.Bitmap(), local));
            Score("Local", offline, scene.Icon is { Text: false } ? "shape" : "reader");
            if (model == null) continue;
            if (shortcut != null)
            {
                localOnly++;
                Score("Hybrid", new(shortcut.Target, shortcut.Kind.ToString(), shortcutMs, false), "local");
                if (hybridOnly) continue;
            }

            string key = keyPrefix + test.Name + "|" + test.Digest + "|" +
                Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(request)));
            if (!cache.TryGetValue(key, out var direct))
            {
                var timer = Stopwatch.StartNew();
                if (coach == null)
                {
                    coach = await lazy!.WarmUpAsync();
                    report.Environment["Cold startup included in " + test.Name] = $"{timer.Elapsed.TotalSeconds:F2} s";
                }
                int before = coach.RequestCount;
                Box? at = null;
                string status;
                try
                {
                    var result = await coach.AdviseAsync(lesson, new Scene(labels, frame.Jpeg()), default);
                    at = result.Target;
                    status = result.Kind.ToString();
                }
                catch (Exception e) when (e is CoachException or HttpRequestException or TaskCanceledException)
                {
                    status = e is TaskCanceledException ? "Timeout" : e is HttpRequestException ? "Transport" : "Protocol";
                }
                direct = new(at, status, timer.Elapsed.TotalMilliseconds, coach.RequestCount != before);
                await File.AppendAllTextAsync(progressPath, JsonSerializer.Serialize(new Checkpoint(key, direct)) + "\n");
            }
            else reused++;
            if (direct.Called)
            {
                attempted++;
                calls.Add(direct.Ms);
            }
            if (!hybridOnly) Score("Model", direct with { Ms = readMs + direct.Ms }, direct.Called ? "model" : "policy");
            if (shortcut == null)
                Score("Hybrid", direct with { Ms = shortcutMs + direct.Ms }, direct.Called ? "model" : "policy");

            void Score(string route, Prediction prediction, string path)
            {
                var mark = prediction.At?.MapTo(original);
                var bounds = item.Bounds;
                var target = new Box(bounds[0], bounds[1], bounds[2], bounds[3]);
                bool correct = mark is { } point && target.Contains(point.CenterX, point.CenterY);
                string result = mark is { } p ? $"point ({p.CenterX:F1}, {p.CenterY:F1})" : $"abstain ({prediction.Status})";
                string detail = $"{path}" + (item.App == null ? "" : " · " + item.App);
                if (inspect) detail += " | " + lesson.Current + " | " + debug;
                report.Record(route, test.Name, "center in annotated box", result, correct, prediction.Ms, detail,
                    mark is { } center ? new(center.CenterX, center.CenterY) : null);
            }
        }
        foreach (var group in report.Samples.GroupBy(r => r.Suite))
        {
            int correct = group.Count(r => r.Passed);
            int pointers = group.Count(r => r.Observed.StartsWith("point ", StringComparison.Ordinal));
            report.Note($"{group.Key} · {correct}/{group.Count()} correct · {pointers - correct} wrong · {group.Count()-pointers} abstain · {pointers} pointers");
            if (group.Count() != cases.Length) report.Failed = true;
        }
        if (model != null)
        {
            report.Note($"Hybrid local decisions {localOnly}/{cases.Length}. Model requests {attempted} including restored records. Restored predictions {reused}.");
            if (calls.Count != 0)
            {
                var ordered = calls.Order().ToArray();
                report.Note($"Timed calls only, including JPEG. First {calls[0]:F0} ms, p50 {ordered[(ordered.Length-1)/2]:F0} ms, p95 {ordered[(int)Math.Ceiling(.95*ordered.Length)-1]:F0} ms.");
            }
            report.Note(hybridOnly ? "Hybrid used inference on unresolved requests only. Managed workers start on demand. The first uncached call includes startup." :
                "Paired run. The same single model response is reused when hybrid requires vision. Hybrid timings are estimated from local routing plus that request.");
            if (report.Samples.Any(r => r.Observed is "abstain (Transport)" or "abstain (Timeout)" or "abstain (Protocol)"))
                report.Note("Transport, timeout and invalid output count as abstentions. See per-case records.");
        }
        report.Note("Timers begin at the decoded frame and include local OCR for privacy, plus any JPEG encoding and inference. No UI Automation, actions or live screens. Reviews count as abstentions.");
    }
}
