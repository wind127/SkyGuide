using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using SkyGuide.Core;

namespace SkyGuide.Desktop.Platform;

/// <summary>Optional, version-pinned models. Never touched by the default offline mode.</summary>
internal static class GrounderPack
{
    public const string Model = "GUI-Owl-1.5-2B-Instruct";
    public const string Weights = Model + ".Q4_K_M.gguf";
    public const string Projector = Model + ".mmproj-Q8_0.gguf";
    public const string Runtime = "llama-b13361-bin-win-cpu-x64.zip";
    private const string Repo = "https://huggingface.co/mradermacher/GUI-Owl-1.5-2B-Instruct-GGUF/resolve/a0592aa615540e507a918bc6281fdbfc1b441361/";
    private const string Binaries = "https://github.com/ggml-org/llama.cpp/releases/download/b13361/";
    public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SkyGuide", "models", "owl-1.5-2b-b13361");
    internal sealed record Part(string Name, string Source, long Length, string Hash);
    internal sealed record ModelFiles(string Alias, Part Language, Part Vision, bool Vulkan = false);
    private const string GpuRuntime = "llama-b13361-bin-win-vulkan-x64.zip";
    private static readonly Part Vulkan = new(GpuRuntime, Binaries + GpuRuntime, 30597316,
        "987B5FC2058FDBEFAC6CD17EEAFB3CC64304ECB3A9A829EA9F1F3B88ED7467E4");

    private static readonly Part[] Parts =
    [
        new(Runtime, Binaries + Runtime, 27350584,
            "1F5697DE2E5A40AEDC7AC3397603E1FF48BABF8EE0E9FDABBB48155E68BA30DD"),
        new(Weights, Repo + Weights, 1107410432,
            "5FD2C77781A14A91128928B5BD313252AAB076B44682396AF4BB2C99667F5EF5"),
        new(Projector, Repo + Projector, 445053216,
            "16748786911F630D0C14869AC28999F77715053A62B2A00D2327021BD6D2AFB7")
    ];

    public static readonly ModelFiles Default = new(Model, Parts[1], Parts[2]);
    private const string QwenRepo = "https://huggingface.co/Qwen/Qwen3-VL-2B-Instruct-GGUF/resolve/52d6c8ffea26cc873ac5ad116f8631268d7eb503/";
    public static readonly ModelFiles Qwen = new("Qwen3-VL-2B-Instruct",
        new("Qwen3VL-2B-Instruct-Q4_K_M.gguf", QwenRepo + "Qwen3VL-2B-Instruct-Q4_K_M.gguf", 1107409952,
            "089D75C52F4B7FFC56BA998FFC50AAE89FCAFC755F9E7208AACCA281DCA6C2AE"),
        new("mmproj-Qwen3VL-2B-Instruct-Q8_0.gguf", QwenRepo + "mmproj-Qwen3VL-2B-Instruct-Q8_0.gguf", 445053216,
            "F9A68FABBA69C3B81E153367B2C7521030B0FA8BB0DE400C9599C8E6725F9C82"));

    internal static bool Available(string folder, ModelFiles? model = null) =>
        Required(model ?? Default).All(p => new FileInfo(Path.Combine(folder, p.Name)) is { Exists: true } file && file.Length == p.Length);

    internal static Part[] Required(ModelFiles model) => [model.Vulkan ? Vulkan : Parts[0], model.Language, model.Vision];

    // Each part resumes independently. Final hashes are also verified at launch, with read locks held.
    internal static async Task DownloadAsync(string folder, ModelFiles model, IProgress<int> progress, CancellationToken ct)
    {
        Directory.CreateDirectory(folder);
        var parts = Required(model);
        long total = parts.Sum(p => p.Length), offset = 0;
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(4) };
        foreach (var part in parts)
        {
            string path = Path.Combine(folder, part.Name), partial = path + ".partial";
            if (File.Exists(path) && await IsValid(path, part, ct))
            {
                offset += part.Length;
                progress.Report((int)(100 * offset / total));
                continue;
            }
            var asset = new VerifiedAsset(new Uri(part.Source), part.Length, part.Hash);
            await using (var stream = new FileStream(partial, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None,
                             64 * 1024, FileOptions.Asynchronous))
            {
                var meter = new ProgressPart(n => progress.Report((int)((offset * 100 + n * part.Length) / total)));
                await asset.ReceiveAsync(http, stream, meter, ct, maxRange: 8 * 1024 * 1024);
            }
            ct.ThrowIfCancellationRequested();
            File.Move(partial, path, overwrite: true);
            offset += part.Length;
        }
    }

    private sealed class ProgressPart(Action<int> report) : IProgress<int>
    {
        public void Report(int value) => report(value);
    }

    private static async Task<bool> IsValid(string path, Part part, CancellationToken ct)
    {
        await using var stream = File.OpenRead(path);
        return stream.Length == part.Length && Convert.ToHexString(await SHA256.HashDataAsync(stream, ct)) == part.Hash;
    }

    internal static async Task VerifyAndExtractAsync(string folder, string output, ModelFiles model,
        List<FileStream> locks, List<string> extracted, CancellationToken ct)
    {
        foreach (var part in Required(model))
        {
            var stream = File.OpenRead(Path.Combine(folder, part.Name));
            locks.Add(stream);
            if (stream.Length != part.Length || Convert.ToHexString(await SHA256.HashDataAsync(stream, ct)) != part.Hash)
                throw new CoachException("图标增强包校验失败。请在设置里重新下载。");
        }
        // The verified archive is read from the same handle used for hashing. No CLI utilities or RPC service.
        using var zip = new ZipArchive(locks[0], ZipArchiveMode.Read, leaveOpen: true);
        string[] binaries = ["llama-server.exe", "llama-server-impl.dll", "llama.dll", "llama-common.dll",
            "ggml.dll", "ggml-base.dll", "libomp.dll", "mtmd.dll"];
        if (model.Vulkan) binaries = [.. binaries, "ggml-vulkan.dll"];
        foreach (var entry in zip.Entries)
        {
            if (entry.FullName != entry.Name || Path.GetFileName(entry.Name) != entry.Name) continue;
            if (!binaries.Contains(entry.Name) && !(entry.Name.StartsWith("ggml-cpu-", StringComparison.Ordinal) &&
                entry.Name.EndsWith(".dll", StringComparison.Ordinal))) continue;
            string path = Path.Combine(output, entry.Name);
            await using (var destination = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                extracted.Add(path); // Include an incomplete entry if extraction is cancelled.
                await using var input = entry.Open();
                await input.CopyToAsync(destination, ct);
            }
            locks.Add(File.OpenRead(path));
        }
        if (binaries.Any(b => !File.Exists(Path.Combine(output, b)))) throw new InvalidDataException("Incomplete model runtime.");
    }
}
