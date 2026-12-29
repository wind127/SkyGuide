using System.Diagnostics;
using System.Net.Http;
using System.Windows.Threading;
using SkyGuide.Core;
using SkyGuide.Desktop.Platform;
using SkyGuide.Desktop.Views;

namespace SkyGuide.Desktop;

/// <summary>
/// Dispatcher-owned capture loop. A slow OCR/model task never blocks sampling, pausing or moving a window.
/// Both session tickets and the capture epoch must match before anything can be displayed.
/// </summary>
internal sealed class LiveLesson : IDisposable
{
    private static readonly HttpClient Http = new(new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false
    }) { Timeout = TimeSpan.FromSeconds(45) };

    private readonly Surface _surface;
    private readonly PracticeWindow? _practice;
    private readonly VisionOptions? _model;
    private readonly LocalReader? _reader;
    private static readonly HttpClient Loopback = new(new HttpClientHandler
    {
        UseProxy = false, AllowAutoRedirect = false, UseCookies = false
    }) { Timeout = TimeSpan.FromSeconds(150) };

    private readonly ICoach? _coach;
    private readonly GrounderPack.ModelFiles? _workerFiles;
    private bool _builtin => _workerFiles != null;
    private bool PointOnly => _builtin || _model?.PointOnly == true;
    private LocalGrounder? _worker;
    private readonly CoachRouter _router = new();
    private readonly bool _preferLocal;
    private readonly DispatcherTimer _timer;
    private readonly LessonSession _session = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private TimeSpan _lastModelCall = TimeSpan.FromSeconds(-5);
    private CancellationTokenSource? _capture;
    private FrameGate _gate;
    private WindowStream? _stream;
    private bool _compatibility;
    private bool _reading, _focused, _disposed;
    private Box _area;
    private bool _practiceChanged = true;
    private Guide? _visible;
    private int _epoch;

    public SessionState State => _session.State;
    public int Remaining => _session.Remaining;
    public string Goal => _session.Goal;
    public string Name => _surface.Name;
    public bool ModelEnabled => _model != null || _builtin;
    public bool Display => _surface.Kind == SurfaceKind.Display;
    public Guide? Current => _session.Current;
    public event Action<string>? Status;
    public event Action<string>? Paused;
    public event Action<Guide>? Result;
    public event Action<Box, Guide?>? Mark;
    public event Action? FocusLost;
    public event Action? HintInvalidated;

    public LiveLesson(Surface surface, PracticeWindow? practice, Preferences options, string goal)
    {
        _surface = surface;
        _practice = practice;
        if (practice == null)
        {
            _model = options.Model;
            _workerFiles = options.Worker;
            _reader = new(options.Ocr);
        }
        else practice.Updated += PracticeChanged;
        _coach = _model == null ? null : _model.PointOnly ? new PointCoach(Loopback, _model) : new VisionCoach(Http, _model);
        _preferLocal = options.PreferLocal;
        _gate = MakeGate();
        _session.Start(goal, ModelEnabled);
        _timer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(230) };
        _timer.Tick += Tick;
    }

    private FrameGate MakeGate() => new(TimeSpan.FromMilliseconds(175),
        TimeSpan.FromMilliseconds(320));

    public void Start()
    {
        if (_disposed) return;
        _capture = new();
        _timer.Start();
        Tick(null, EventArgs.Empty);
    }

    public void Ask(string question)
    {
        if (State != SessionState.Running) return;
        _session.Ask(question);
        Recheck();
    }

    public void Recheck()
    {
        if (State != SessionState.Running) return;
        ResetFrame();
        Status?.Invoke(PanelLanguage.Pick("正在重新观察", "Checking again"));
        Tick(null, EventArgs.Empty);
    }

    public void Redraw() => Mark?.Invoke(_area, _visible);

    private void PracticeChanged()
    {
        _practiceChanged = true;
        _session.Invalidate();
        ClearMark();
    }

    private void ClearMark()
    {
        bool hadHint = _visible != null;
        _visible = null;
        Mark?.Invoke(_area, null);
        if (hadHint && !_disposed) HintInvalidated?.Invoke();
    }

    private void ResetFrame()
    {
        _epoch++;
        _gate = MakeGate();
        _practiceChanged = true;
        _session.Invalidate();
        ClearMark();
    }

    public void Pause(string reason = "")
    {
        if (State != SessionState.Running) return;
        _timer.Stop();
        _session.Pause();
        _worker?.Dispose();
        _worker = null;
        _capture?.Cancel();
        _capture?.Dispose();
        _capture = null;
        CloseStream();
        ResetFrame();
        Paused?.Invoke(reason);
    }

    public void Resume()
    {
        if (State != SessionState.Paused || _disposed) return;
        _session.AuthorizeNextBatch();
        _session.Resume();
        Start();
    }

    private bool Ready()
    {
        if (_surface.Kind != SurfaceKind.Window) return true;
        if (Native.GetForegroundWindow() == _surface.Handle) _focused = true;
        else if (!_surface.CanShow()) _focused = false;
        return _focused;
    }

    private void CloseStream()
    {
        _stream?.Dispose();
        _stream = null;
        _reader?.Forget();
    }

    private async Task<Pixels?> ObserveWindow(Box bounds, CancellationToken ct)
    {
        if (!_compatibility && _surface.Kind == SurfaceKind.Window)
        {
            try
            {
                _stream ??= new WindowStream(_surface.Handle);
                return await _stream.ReadAsync(ct);
            }
            catch (UnauthorizedAccessException)
            {
                throw new CoachException(PanelLanguage.Pick("系统不允许采集这个窗口。请检查应用与系统的屏幕捕获权限。", "Check the app and Windows screen capture permissions."));
            }
            catch (Exception ex) when (!ct.IsCancellationRequested && ex is TimeoutException or NotSupportedException
                or System.Runtime.InteropServices.COMException or InvalidOperationException)
            {
                CloseStream();
                _compatibility = true;
            }
        }
        return await Capture.ReadAsync(_surface, bounds, ct);
    }

    private async void Tick(object? sender, EventArgs e)
    {
        if (_reading || _capture == null || State != SessionState.Running) return;
        _reading = true;
        CancellationToken captureCancellation = _capture.Token;
        var epoch = _epoch;
        try
        {
            if (!_surface.TryGetArea(out var next))
            {
                Pause(PanelLanguage.Pick("观察对象不可见、已最小化或已关闭。请恢复窗口后继续，或结束并重新选择。", "Restore the window before resuming, or stop and select another source."));
                return;
            }
            if (!Ready())
            {
                CloseStream();
                if (_area.IsValid)
                {
                    ResetFrame();
                    _area = default;
                    FocusLost?.Invoke();
                }
                Status?.Invoke(PanelLanguage.Pick("请切回所选窗口", "Return to the selected window"));
                return;
            }

            Pixels? pixels = null;
            if (_practice != null) next = _practice.ContentArea();
            else
            {
                pixels = await ObserveWindow(next, captureCancellation);
                if (captureCancellation.IsCancellationRequested || epoch != _epoch) return;
                if (!Ready())
                {
                    CloseStream();
                    ResetFrame();
                    _area = default;
                    FocusLost?.Invoke();
                    return;
                }
                if (pixels == null) return;
                if (_stream != null) next = WindowStream.MatchBounds(_surface.Handle, next, pixels);
            }
            if (_area != next)
            {
                bool resized = _area.Width != next.Width || _area.Height != next.Height;
                _area = next;
                if (resized) ClearMark();
                else Redraw();
                if (_practice != null && resized) _practiceChanged = true;
            }
            if (_practice != null)
            {
                if (!_practiceChanged) return;
                _practiceChanged = false;
                var scene = new Scene(_practice.ReadLabels());
                _ = Analyze(_practice.RenderPractice(), scene);
                return;
            }

            switch (_gate.Observe(pixels!.Signal, _clock.Elapsed))
            {
                case FrameDecision.Ignore:
                    break;
                case FrameDecision.Changed:
                    if (_session.InvalidateFrame())
                    {
                        Pause(PanelLanguage.Pick("画面连续变化，已中断三次模型请求。请等画面稳定后再继续。", "Three requests were interrupted. Wait for a stable view before resuming."));
                        return;
                    }
                    ClearMark();
                    Status?.Invoke(PanelLanguage.Pick("画面变化中", "View changing"));
                    break;
                case FrameDecision.Analyze:
                    _ = Analyze(pixels, null);
                    break;
            }
        }
        catch (Exception) when (captureCancellation.IsCancellationRequested || epoch != _epoch) { }
        catch (Exception ex)
        {
            Pause(ex is CoachException ? ex.Message : PanelLanguage.Pick("画面暂时不可用，请检查所选窗口和系统权限。", "Check the selected window and capture permissions."));
        }
        finally { _reading = false; }
    }

    private async Task Analyze(Pixels? pixels, Scene? scene)
    {
        var observation = _session.BeginObservation();
        if (observation == null)
        {
            Pause(PanelLanguage.Pick("本次模型分析额度已用完。继续将再授权最多 30 次分析，可能产生费用。", "Limit reached. Resuming authorizes up to 30 more analyses and may incur charges."));
            return;
        }
        Status?.Invoke(ModelEnabled ? PanelLanguage.Pick("正在分析", "Analyzing") : PanelLanguage.Pick("正在识别", "Reading screen"));
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(observation.Cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(PointOnly ? 255 : 50));
        var ct = timeout.Token;
        try
        {
            if (scene == null)
            {
                var controls = _surface.Kind == SurfaceKind.Window && _model == null
                    ? ControlReader.ReadAsync(_surface, _area, ct) : null;
                var labels = await Task.Run(() => _reader!.ReadAsync(pixels!, ct), ct);
                IReadOnlyList<Label> accessible = [];
                if (controls != null)
                {
                    try
                    {
                        accessible = await controls.WaitAsync(TimeSpan.FromMilliseconds(180), ct);
                        labels = ControlReader.Merge(labels, accessible);
                    }
                    catch (TimeoutException) { /* OCR is already available. */ }
                }
                scene = await IconReader.ReadAsync(observation.Lesson, pixels!, labels, accessible, ct);
                ct.ThrowIfCancellationRequested();
            }
            else if (_practice != null && pixels != null)
                scene = await IconReader.ReadAsync(observation.Lesson, pixels, scene.Labels, [], ct);
            if (!_session.IsCurrent(observation) || !Ready()) return;
            var guidance = PointOnly
                ? await _router.BeforePointAsync(observation.Lesson, scene, _preferLocal, ct)
                : await _router.TryLocalAsync(observation.Lesson, scene, ModelEnabled, _preferLocal, ct);
            if (guidance == null)
            {
                TimeSpan wait = _lastModelCall + TimeSpan.FromMilliseconds(2800) - _clock.Elapsed;
                if (wait > TimeSpan.Zero) await Task.Delay(wait, ct);
                if (_builtin || _model!.SendImage) scene = scene with { Jpeg = await Task.Run(pixels!.Jpeg, ct) };
                if (!_session.IsCurrent(observation) || !Ready()) return;
                if (!_session.ReserveModelCall(observation))
                {
                    Pause(PointOnly ? PanelLanguage.Pick("已达到 30 次本机定位上限。请确认后继续。", "30 local searches completed. Confirm to continue.") :
                        PanelLanguage.Pick("本次模型分析额度已用完。继续将再授权最多 30 次分析，可能产生费用。", "Limit reached. Resuming authorizes up to 30 more analyses and may incur charges."));
                    return;
                }
                Status?.Invoke(PointOnly ? PanelLanguage.Pick("本机定位中，可随时暂停", "Searching locally. Pause at any time.") : PanelLanguage.Pick("正在询问模型", "Waiting for model"));
                _lastModelCall = _clock.Elapsed;
                ICoach coach = _builtin ? _worker ??= new LocalGrounder(model: _workerFiles) : _coach!;
                guidance = await coach.AdviseAsync(observation.Lesson, scene, ct);
            }
            if (!_session.IsCurrent(observation) || !Ready()) return;
            if (!_session.TryCommit(observation, guidance)) return;
            _visible = guidance;
            Status?.Invoke(_practice == null ? PanelLanguage.Pick("正在观察", "Watching") : PanelLanguage.Pick("本地练习中", "Practice"));
            Redraw();
            Result?.Invoke(guidance);
        }
        catch (Exception) when (!_session.IsCurrent(observation)) { }
        catch (Exception ex)
        {
            Pause(ex switch
            {
                CoachException => ex.Message,
                OperationCanceledException => PanelLanguage.Pick("分析超时，请稍后重试或改用本地指导。", "Request timed out. Retry or use local guidance."),
                HttpRequestException => PanelLanguage.Pick("模型服务无法连接。请检查网络、地址与服务是否已启动。", "Check your network, model address and service."),
                _ => PanelLanguage.Pick("分析没有完成，请检查识别语言和所选窗口。", "Check the recognition language and selected window.")
            });
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _timer.Stop();
        _timer.Tick -= Tick;
        if (_practice != null) _practice.Updated -= PracticeChanged;
        _session.Dispose();
        _capture?.Cancel();
        _capture?.Dispose();
        _worker?.Dispose();
        _worker = null;
        _capture = null;
        CloseStream();
        ClearMark();
    }
}
