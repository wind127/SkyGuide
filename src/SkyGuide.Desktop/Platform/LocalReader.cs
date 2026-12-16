using System.IO;
using System.Security.Cryptography;
using SkyGuide.Core;

namespace SkyGuide.Desktop.Platform;

/// <summary>Use the signed-off local OCR assets when present. Explicit Windows language choices override this.</summary>
internal sealed class LocalReader(string? language)
{
    public static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "models", "ocr");
    public const string EnhancedName = "PP-OCRv4";
    public static bool Installed => File.Exists(Path.Combine(Folder, "det.onnx")) && File.Exists(Path.Combine(Folder, "rec.onnx"));

    private static readonly Lazy<NeuralOcr> Shared = new(OpenPack);
    private readonly Lazy<ScreenReader> _system = new(() => new ScreenReader(language));
    private readonly bool _enhanced = Installed && (language == null || language == EnhancedName);
    private volatile NeuralOcr.RegionCache _cache = new();
    public int ReusedRegions => _cache.Hits;
    public void Forget() => _cache = new();

    private static NeuralOcr OpenPack()
    {
        Verify("det.onnx", "D2A7720D45A54257208B1E13E36A8479894CB74155A5EFE29462512D42F49DA9");
        Verify("rec.onnx", "48FC40F24F6D2A207A2B1091D3437EB3CC3EB6B676DC3EF9C37384005483683B");
        return new(Folder);
    }

    private static void Verify(string name, string digest)
    {
        using var input = File.OpenRead(Path.Combine(Folder, name));
        if (Convert.ToHexString(SHA256.HashData(input)) != digest)
            throw new CoachException("本地识别模型校验失败。请重新解压安装包，或选择 Windows 文字识别语言。");
    }

    public Task<IReadOnlyList<Label>> ReadAsync(Pixels frame, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return _enhanced ? Task.FromResult(Shared.Value.Read(frame, ct, _cache)) : _system.Value.ReadAsync(frame, ct);
    }
}
