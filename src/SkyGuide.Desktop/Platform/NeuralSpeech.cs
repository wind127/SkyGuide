using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using NAudio.Wave;
using SherpaOnnx;
using SkyGuide.Core;

namespace SkyGuide.Desktop.Platform;

/// <summary>Optional local Paraformer. No microphone bytes are sent to a server.</summary>
internal sealed class NeuralSpeech : IDisposable
{
    public static string DirectoryPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SkyGuide", "models", "paraformer");
    public static bool Installed => Files.All(f => File.Exists(Path.Combine(DirectoryPath, f.Name)));
    private const string Source = "https://huggingface.co/csukuangfj/sherpa-onnx-paraformer-zh-small-2024-03-09/resolve/63ddc3cd0f2810b68289a7b3876e62ef5d53d6df/";
    private static readonly (string Name, string Digest, long Length)[] Files =
    [
        ("tokens.txt", "4B2D964E18B9CF139B473003B6698FB2ED9A2A5EC55B93DAA677B28F578897AA", 75352),
        ("model.int8.onnx", "3EF6C19369B912F7CAF3CEF8E545C5CCD1A33D9D7EC792A46668DC41C4B229EC", 81828675)
    ];

    private readonly object _sync = new();
    private OfflineRecognizer? _model;
    private bool _disposed;

    public static Task InstallAsync(IProgress<int> progress, CancellationToken ct) =>
        DownloadAsync(DirectoryPath, progress, ct);

    internal static async Task DownloadAsync(string folder, IProgress<int> progress, CancellationToken ct)
    {
        Directory.CreateDirectory(folder);
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(12) };
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromMinutes(15));
        var token = timeout.Token;
        foreach (var part in Files)
        {
            var destination = Path.Combine(folder, part.Name);
            string tmp = destination + ".partial";
            var asset = new VerifiedAsset(new Uri(Source + part.Name), part.Length, part.Digest);
            await using (var output = new FileStream(tmp, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 65536, true))
            {
                await asset.ReceiveAsync(http, output, part.Name == "tokens.txt" ? new Progress<int>() : progress, token);
            }
            token.ThrowIfCancellationRequested();
            File.Move(tmp, destination, true);
        }
    }

    private static OfflineRecognizer Load(string folder)
    {
        foreach (var part in Files)
        {
            using var file = File.OpenRead(Path.Combine(folder, part.Name));
            if (file.Length != part.Length || Convert.ToHexString(SHA256.HashData(file)) != part.Digest)
                throw new InvalidDataException("Voice model checksum failed.");
        }

        var config = new OfflineRecognizerConfig();
        config.FeatConfig.SampleRate = Utterance.Rate;
        config.FeatConfig.FeatureDim = 80;
        config.ModelConfig.NumThreads = 2;
        config.ModelConfig.Provider = "cpu";
        config.ModelConfig.Tokens = Path.Combine(folder, "tokens.txt");
        config.ModelConfig.Paraformer.Model = Path.Combine(folder, "model.int8.onnx");
        return new OfflineRecognizer(config);
    }

    public string Transcribe(float[] audio, int rate, string folder)
    {
        if (audio.Length == 0) return "";
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _model ??= Load(folder);
            using var stream = _model.CreateStream();
            stream.AcceptWaveform(rate, audio);
            _model.Decode(stream);
            return stream.Result.Text.Trim();
        }
    }

    public static async Task<float[]> RecordAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var done = new TaskCompletionSource<float[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var turn = new Utterance();
        using var device = new WaveInEvent { WaveFormat = new WaveFormat(Utterance.Rate, 16, 1), BufferMilliseconds = 50 };
        device.DataAvailable += (_, args) =>
        {
            if (ct.IsCancellationRequested || done.Task.IsCompleted) return;
            turn.Push(MemoryMarshal.Cast<byte, short>(args.Buffer.AsSpan(0, args.BytesRecorded)));
            if (turn.Finished) done.TrySetResult(turn.Audio());
        };
        device.RecordingStopped += (_, args) =>
            done.TrySetException(args.Exception ?? new IOException("Input stopped."));
        using var cancel = ct.Register(() => done.TrySetCanceled(ct));
        device.StartRecording();
        try { return await done.Task.WaitAsync(TimeSpan.FromSeconds(23), ct); }
        finally { device.StopRecording(); }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            _disposed = true;
            _model?.Dispose();
        }
    }
}
