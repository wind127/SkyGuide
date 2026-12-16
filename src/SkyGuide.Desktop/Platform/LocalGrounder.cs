using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Microsoft.Win32.SafeHandles;
using SkyGuide.Core;

namespace SkyGuide.Desktop.Platform;

/// <summary>One optional, verified worker per lesson. No shell or user-provided executable or arguments.</summary>
internal sealed class LocalGrounder : ICoach, IDisposable
{
    private static readonly HttpClient Http = new(new HttpClientHandler
    {
        UseProxy = false, AllowAutoRedirect = false, UseCookies = false
    }) { Timeout = TimeSpan.FromSeconds(150) };

    private readonly string _folder;
    private readonly GrounderPack.ModelFiles _model;
    private readonly int _minTokens, _maxTokens;
    private readonly List<FileStream> _locks = [];
    private readonly List<string> _extracted = [];
    private static readonly List<Task> PendingCleanup = [];
    private readonly CancellationTokenSource _stop = new();
    private readonly Lazy<Task<PointCoach>> _start;
    private readonly Process _worker = new();
    private SafeFileHandle? _job;
    private DirectoryInfo? _temp;
    private int _closed;

    internal LocalGrounder(string? folder = null, GrounderPack.ModelFiles? model = null,
        int minTokens = 128, int maxTokens = 384)
    {
        if (minTokens < 128 || maxTokens > 3000 || maxTokens < minTokens) throw new ArgumentOutOfRangeException(nameof(minTokens));
        _model = model ?? GrounderPack.Default;
        _minTokens = minTokens;
        _maxTokens = maxTokens;
        _folder = folder ?? GrounderPack.Folder;
        _start = new(() => Task.Run(() => StartAsync(_stop.Token)));
    }

    internal int WorkerId => _worker.Id;
    internal string? RuntimeDirectory => _temp?.FullName;
    internal Task Cleanup { get; private set; } = Task.CompletedTask;
    internal Task<PointCoach> WarmUpAsync() => _start.Value;

    public async Task<Guide> AdviseAsync(Lesson lesson, Scene scene, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        ObjectDisposedException.ThrowIf(_closed != 0, this);
        if (GuidancePolicy.IsSensitive(lesson, scene)) return GuidancePolicy.Private(lesson.English);
        var model = await _start.Value.WaitAsync(cancellation);
        if (_worker.HasExited) throw new CoachException("本机视觉服务已退出，请暂停后继续，或改用本地指导。");
        return await model.AdviseAsync(lesson, scene, cancellation);
    }

    private async Task<PointCoach> StartAsync(CancellationToken stop)
    {
        if (!GrounderPack.Available(_folder, _model)) throw new CoachException("请在设置中下载本机图标增强包。");
        _temp = Directory.CreateTempSubdirectory("SkyGuide-vision-");
        await GrounderPack.VerifyAndExtractAsync(_folder, _temp.FullName, _model, _locks, _extracted, stop);
        stop.ThrowIfCancellationRequested();
        int port;
        using (var probe = new TcpListener(IPAddress.Loopback, 0))
        {
            probe.Start();
            port = ((IPEndPoint)probe.LocalEndpoint).Port;
        }
        string url = $"http://127.0.0.1:{port}";
        string key = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var info = new ProcessStartInfo(Path.Combine(_temp.FullName, "llama-server.exe"))
        {
            UseShellExecute = false, WorkingDirectory = _temp.FullName,
            CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden,
            RedirectStandardError = true, RedirectStandardOutput = true
        };
        info.Environment.Clear();
        string system = Environment.GetFolderPath(Environment.SpecialFolder.System);
        info.Environment["SystemRoot"] = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        info.Environment["PATH"] = system;
        info.Environment["TEMP"] = info.Environment["TMP"] = _temp.FullName;
        info.Environment["LLAMA_API_KEY"] = key;
        string[] args =
        [
            "--model", Path.GetFullPath(Path.Combine(_folder, _model.Language.Name)),
            "--mmproj", Path.GetFullPath(Path.Combine(_folder, _model.Vision.Name)),
            "--alias", _model.Alias, "-c", "4096", "-np", "1", "-ngl", _model.Vulkan ? "99" : "0", "-t", "3",
            "--threads-batch", "4", "--threads-http", "2", "--flash-attn", "on", "--cache-ram", "0", "--no-webui", "--no-slots",
            "--host", "127.0.0.1", "--port", port.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "--reasoning", "off", "--image-min-tokens", _minTokens.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "--image-max-tokens", _maxTokens.ToString(System.Globalization.CultureInfo.InvariantCulture), "--no-warmup"
        ];
        foreach (string arg in args) info.ArgumentList.Add(arg);

        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _worker.StartInfo = info;
        _worker.EnableRaisingEvents = true;
        _worker.Exited += (_, _) => ready.TrySetException(new CoachException(_model.Vulkan ?
            "显卡模式启动失败。请关闭 Vulkan 加速，下载 CPU 运行库后再试。" :
            "本机视觉服务没有启动，请检查内存或重装增强包。"));
        // Trust readiness from this exact worker, never a different listener already using the port.
        _worker.ErrorDataReceived += (_, e) =>
        {
            if (e.Data?.TrimEnd().EndsWith("listening on " + url, StringComparison.Ordinal) == true)
                ready.TrySetResult();
        };
        _worker.OutputDataReceived += (_, _) => { };
        if (!_worker.Start()) throw new CoachException("无法启动本机视觉服务。");
        try
        {
            _job = WorkerJob.Attach(_worker);
            _worker.BeginErrorReadLine();
            _worker.BeginOutputReadLine();
            await ready.Task.WaitAsync(TimeSpan.FromSeconds(90), stop);
        }
        catch
        {
            if (!_worker.HasExited) _worker.Kill();
            throw;
        }
        return new PointCoach(Http, new(url + "/v1/chat/completions", _model.Alias, key, true, true, true));
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _closed, 1) != 0) return;
        _stop.Cancel();
        Cleanup = Task.Run(CloseAsync);
        lock (PendingCleanup)
        {
            PendingCleanup.RemoveAll(t => t.IsCompleted);
            PendingCleanup.Add(Cleanup);
        }
    }

    // A normal app shutdown should also let the worker release its temporary libraries.
    internal static void FinishShutdown()
    {
        Task[] pending;
        lock (PendingCleanup) pending = PendingCleanup.ToArray();
        try { Task.WaitAll(pending, TimeSpan.FromSeconds(3)); }
        catch (AggregateException) { /* The job handle is also closed by Windows on exit. */ }
    }

    private async Task CloseAsync()
    {
        if (_start.IsValueCreated)
        {
            try { await _start.Value; }
            catch (Exception) { /* A cancelled startup may still hold files. */ }
        }
        _job?.Dispose(); // Windows closes this job on process exit too.
        if (_job != null)
        {
            try { await _worker.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10)); }
            catch (TimeoutException) { }
        }
        _worker.Dispose();
        _stop.Dispose();
        foreach (var stream in _locks) stream.Dispose();
        if (_temp == null) return;
        for (int attempt = 0; attempt < 6; attempt++)
        {
            try
            {
                // Only files we created. Never traverse a directory or delete model files.
                foreach (var path in _extracted) File.Delete(path);
                _temp.Delete(recursive: false);
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Windows can still have an image mapped briefly after WaitForExit.
                await Task.Delay(80 * (attempt + 1));
            }
        }
    }

    private static class WorkerJob
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct Limits
        {
            public long PerProcessUserTime, PerJobUserTime;
            public uint Flags;
            public nuint MinWorkingSet, MaxWorkingSet;
            public uint ProcessLimit;
            public nuint Affinity;
            public uint PriorityClass, SchedulingClass;
            public ulong Reads, Writes, Other, BytesRead, BytesWritten, OtherBytes;
            public nuint ProcessMemory, JobMemory, PeakProcessMemory, PeakJobMemory;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern SafeFileHandle CreateJobObject(nint attributes, string? name);

        [DllImport("kernel32.dll")]
        private static extern bool SetInformationJobObject(SafeFileHandle job, int type, ref Limits limits, int length);

        [DllImport("kernel32.dll")]
        private static extern bool AssignProcessToJobObject(SafeFileHandle job, SafeProcessHandle process);

        public static SafeFileHandle Attach(Process worker)
        {
            var job = CreateJobObject(0, null);
            const int extended = 9;
            const uint killOnClose = 0x2000;
            var limits = new Limits { Flags = killOnClose };
            if (!job.IsInvalid && SetInformationJobObject(job, extended, ref limits, Marshal.SizeOf<Limits>()) &&
                AssignProcessToJobObject(job, worker.SafeHandle)) return job;
            job.Dispose();
            throw new CoachException("当前 Windows 环境无法为本机视觉服务设置自动退出保护。");
        }
    }
}
