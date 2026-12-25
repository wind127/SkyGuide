using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using SkyGuide.Core;
using SkyGuide.Desktop.Platform;

namespace SkyGuide.Desktop.Views;

public partial class MainWindow : Window
{
    private Preferences _options = new();
    private readonly Speech _speech;
    private readonly Dialogue _dialogue = new();
    private readonly Overlay _overlay = new();
    private PracticeWindow? _practice;
    private LiveLesson? _lesson;
    private bool _excluded, _pauseKey, _micKey;
    private nint _hwnd;
    private string _lastRead = "";
    private Box? _lastAnchor;
    internal Guide? Presented => _lesson?.Current;

    public MainWindow()
    {
        InitializeComponent();
        MaxHeight = Math.Min(MaxHeight, SystemParameters.WorkArea.Height - 24);
        _speech = new(Dispatcher);
        _speech.Changed += VoiceChanged;
        _speech.Hypothesis += text => ShowNotice(text);
        _speech.Heard += Heard;
        _speech.Failure += message => { StopDialogue(); ShowNotice(message); };
        _speech.FinishedSpeaking += WaitForNextQuestion;
        Scope.ItemsSource = new[] { "窗口", "显示器" };
        Scope.SelectedIndex = 0;
        Sources.SelectionChanged += (_, _) =>
        {
            PickHint.Visibility = Sources.SelectedItem == null ? Visibility.Visible : Visibility.Collapsed;
            Consent.IsChecked = false;
        };
        Sources.DropDownOpened += (_, _) => LoadSources();
        Goal.TextChanged += (_, _) => GoalHint.Visibility = Goal.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        Question.TextChanged += (_, _) => QuestionHint.Visibility = Question.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        Settings.Closed += FinishSettings;
        Settings.Notice += ShowNotice;
        StateChanged += (_, _) =>
        {
            if (WindowState == WindowState.Minimized)
            {
                StopDialogue();
                _lesson?.Pause("助手最小化时已暂停观察。");
            }
        };
        LocationChanged += (_, _) => _lesson?.Redraw();
        SizeChanged += (_, _) => _lesson?.Redraw();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;
        _excluded = Native.SetWindowDisplayAffinity(_hwnd, 0x11);
        HwndSource.FromHwnd(_hwnd)?.AddHook(Hotkey);
    }

    private nint Hotkey(nint hwnd, int message, nint id, nint data, ref bool handled)
    {
        if (message != 0x312 || _lesson == null) return 0;
        if (id == 1) TogglePause(this, new());
        else if (id == 2 && _lesson.State == SessionState.Running) ToggleMic(this, new());
        else return 0;
        handled = true;
        return 0;
    }

    private void HandleKeys(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        if (_dialogue.Active || _speech.Listening || _speech.Speaking) { StopDialogue(); ShowNotice(""); }
        else if (_lesson?.State == SessionState.Running) _lesson.Pause();
        e.Handled = true;
    }

    private void MoveWindow(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    private void MinimizeApp(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void CloseApp(object sender, RoutedEventArgs e) => Close();

    private void ShowNotice(string text)
    {
        Notice.Text = text;
        NoticeBar.Visibility = text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void ChangeScope(object sender, RoutedEventArgs e)
    {
        Sources.ItemsSource = null;
        PickHint.Text = Scope.SelectedIndex == 0 ? "选择一个已打开的窗口" : "请选择显示器";
        UpdateDisclosure();
    }

    private void RefreshSources(object sender, RoutedEventArgs e)
    {
        LoadSources();
        if (Sources.Items.Count > 0) Sources.IsDropDownOpen = true;
    }

    private void LoadSources()
    {
        var before = Sources.SelectedItem as Surface;
        var available = Scope.SelectedIndex == 0 ? Surface.Windows() : Surface.Displays();
        Sources.ItemsSource = available;
        Sources.SelectedItem = available.Find(x => x == before);
        ShowNotice(available.Count > 0 ? "" : "没有找到可用的观察对象，请打开要学习的软件后刷新。");
    }

    private void ShowSettings(object sender, RoutedEventArgs e)
    {
        if (_lesson != null) return;
        _speech.Stop();
        ShowNotice("");
        Setup.Visibility = ConfigButton.Visibility = Visibility.Collapsed;
        Settings.Visibility = Visibility.Visible;
        Settings.Open(_options);
        KeepInView();
    }

    private void FinishSettings(Preferences? preferences)
    {
        if (preferences != null) _options = preferences;
        ShowNotice("");
        Settings.Visibility = Visibility.Collapsed;
        Setup.Visibility = ConfigButton.Visibility = Visibility.Visible;
        UpdateDisclosure();
        KeepInView();
    }

    private void UpdateDisclosure()
    {
        var model = _options.Model;
        if (_options.Worker != null || model?.PointOnly == true)
        {
            string source = _options.Worker != null ? _options.WorkerName : model!.Endpoint.Authority;
            EngineSummary.Text = $"图标增强 · {source}";
            Consent.Visibility = Visibility.Visible;
            Consent.IsChecked = false;
            ConsentText.Text = (Scope.SelectedIndex == 1 ? "允许观察整个所选显示器，包括通知和其他窗口。" : "") +
                $"同意将画面和当前问题交给{source}定位，最多 30 次。";
            return;
        }
        string data = model?.SendImage == true ? "画面、文字和对话" : "识别文字和对话";
        EngineSummary.Text = model == null ? "本地指导 · 画面仅在本机处理" : $"{model.Endpoint.Host} · {(model.SendImage ? "视觉模式" : "仅文字")}";
        Consent.Visibility = model != null || Scope.SelectedIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
        Consent.IsChecked = false;
        ConsentText.Text = (Scope.SelectedIndex == 1 ? "我允许观察整个所选显示器，包括通知和其他窗口。" : "") +
            (model != null ? $"我同意向 {model.Endpoint.Authority} 发送{data}，本次最多 30 次分析，可能产生费用。" : "");
    }

    private void KeepInView() => Dispatcher.InvokeAsync(() =>
    {
        var work = SystemParameters.WorkArea;
        if (work.Contains(new Point(Left, Top)) && Top + ActualHeight > work.Bottom)
            Top = Math.Max(work.Top, work.Bottom - ActualHeight - 8);
    }, System.Windows.Threading.DispatcherPriority.Loaded);

    private void GoalKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Return) return;
        e.Handled = true;
        Begin(sender, e);
    }

    private void Begin(object sender, RoutedEventArgs e)
    {
        if (Sources.SelectedItem is not Surface surface) { ShowNotice("请先选择要观察的窗口或显示器。"); return; }
        if (string.IsNullOrWhiteSpace(Goal.Text)) { ShowNotice("请说出或输入一个目标。"); Goal.Focus(); return; }
        if (Consent.Visibility == Visibility.Visible && Consent.IsChecked != true)
        {
            ShowNotice("请先核对观察范围与数据去向。");
            return;
        }
        if (surface.Kind == SurfaceKind.Display && !_excluded)
        {
            ShowNotice("系统无法从画面中排除助手面板，请选择单个窗口。");
            return;
        }
        if (!surface.TryGetArea(out _)) { ShowNotice("所选对象已不可用，请刷新列表。"); return; }
        StartSession(surface, Goal.Text.Trim());
    }

    private void StartPractice(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string tag } || !Enum.TryParse<Exercise>(tag, out var exercise)) return;
        LaunchPractice(exercise);
    }

    internal void LaunchPractice(Exercise exercise)
    {
        var work = SystemParameters.WorkArea;
        _practice = new(exercise)
        {
            WindowStartupLocation = WindowStartupLocation.Manual,
            Width = Math.Clamp(work.Width - Width - 70, 480, 960),
            Height = Math.Clamp(work.Height - 90, 380, 675)
        };
        double start = Math.Max(work.Left, work.Left + (work.Width - Width - _practice.Width - 24) / 2);
        _practice.Left = start;
        _practice.Top = work.Top + (work.Height - _practice.Height) / 2;
        Left = Math.Min(work.Right - Width - 8, start + _practice.Width + 24);
        Top = _practice.Top;
        _practice.Show();
        AttachPractice(_practice);
    }

    internal void AttachPractice(PracticeWindow window)
    {
        _practice = window;
        window.Closed += PracticeClosed;
        var handle = new WindowInteropHelper(window).Handle;
        StartSession(new(SurfaceKind.Practice, "SkyGuide 练习画布", handle, (uint)Environment.ProcessId), window.Goal);
    }

    private void StartSession(Surface surface, string goal)
    {
        _speech.Stop();
        ShowNotice("");
        try { _lesson = new(surface, _practice, _options, goal); }
        catch (Exception)
        {
            ShowNotice("无法启动文字识别，请检查 Windows OCR 语言包或先体验本地练习。");
            return;
        }
        Setup.Visibility = ConfigButton.Visibility = Visibility.Collapsed;
        Coaching.Visibility = SpeakToggle.Visibility = FoldButton.Visibility = GuideBody.Visibility = Visibility.Visible;
        FoldButton.Content = "\uE70E";
        Topmost = true;
        _lastRead = "";
        ActiveGoal.Text = "目标　" + goal;
        ActiveGoal.ToolTip = goal;
        ScopeName.Text = surface.Name;
        Question.Clear();
        SetHint(new(GuideKind.Wait, "准备观察", "请保持所选画面可见。你可以随时暂停。"));
        if (_practice == null)
        {
            var work = SystemParameters.WorkArea;
            Left = work.Right - Width - 18;
            Top = work.Top + 24;
        }
        if (ShowInTaskbar)
        {
            _pauseKey = Native.RegisterHotKey(_hwnd, 1, 0x4003, 0x47);
            _micKey = Native.RegisterHotKey(_hwnd, 2, 0x4003, 0x20);
        }
        _lesson.Status += value => { if (!_speech.Listening) Status.Text = value; UpdateNote(); };
        _lesson.FocusLost += () =>
        {
            if (_dialogue.Active || _speech.Listening || _speech.Speaking)
            {
                StopDialogue();
                ShowNotice("已停止语音，请切回所选窗口。");
            }
        };
        _lesson.Result += OnResult;
        _lesson.Mark += Annotate;
        _lesson.HintInvalidated += () =>
        {
            WhyButton.IsEnabled = ReadOnce.IsEnabled = false;
            HintBackground.Opacity = .55;
            if (!_dialogue.Active && _speech.Speaking)
            {
                _lastRead = "";
                _speech.Stop();
            }
        };
        _lesson.Paused += reason =>
        {
            StopDialogue();
            Status.Text = "已暂停观察";
            Dot.Fill = (Brush)FindResource("Amber");
            PauseButton.Content = _lesson?.Remaining == 0 ? "再授权 30 次" : "继续";
            GuideBody.Visibility = Visibility.Visible;
            FoldButton.Content = "\uE70E";
            GuideBody.IsEnabled = false;
            ShowNotice(reason);
            UpdateNote();
        };
        PrepareLive();
        _lesson.Start();
        KeepInView();
    }

    private void Annotate(Box area, Guide? guide)
    {
        if (guide?.Target == null || _lesson == null || _lesson.State != SessionState.Running)
        {
            _overlay.Clear();
            _lastAnchor = null;
            return;
        }
        Box? panel = Native.GetWindowRect(_hwnd, out var rect) ? rect.Bounds : null;
        Box anchor = guide.Target.Value.MapTo(area);
        if (panel is { } frame && _lastAnchor != anchor && frame.Intersect(anchor.Pad(10)).Area > 0)
        {
            _lastAnchor = anchor;
            var screen = Surface.Displays().Find(s => s.FixedArea.Contains(frame.CenterX, frame.CenterY));
            if (screen != null)
            {
                // Give the system taskbar room along the bottom. Never move another application's window.
                var work = screen.FixedArea with { Height = screen.FixedArea.Height - 72 };
                Box free = PanelPlacement.MoveAside(frame, anchor, work);
                if (free != frame)
                {
                    Native.SetWindowPos(_hwnd, 0, (int)free.X, (int)free.Y, 0, 0, 0x15);
                    panel = free;
                }
            }
        }
        _overlay.Present(area, guide, panel, _lesson.Display);
        if (_lesson.Display && !_overlay.Excluded) ShowNotice("系统无法排除标注，已改用面板文字提示。");
    }

    private void PrepareLive()
    {
        Status.Text = "正在观察";
        Dot.Fill = (Brush)FindResource("Good");
        PauseButton.Content = "暂停";
        GuideBody.IsEnabled = true;
        WhyButton.IsEnabled = ReadOnce.IsEnabled = false;
        SpeakToggle.Foreground = (Brush)FindResource(_options.ReadAloud ? "Blue" : "Subtle");
        SpeakToggle.Content = _options.ReadAloud ? "\uE767" : "\uE74F";
        SpeakToggle.ToolTip = _options.ReadAloud ? "关闭语音播报" : "开启语音播报";
        ShowNotice("");
        UpdateNote();
    }

    private void UpdateNote()
    {
        if (_lesson == null) return;
        string mode = _lesson.ModelEnabled
            ? $"{_options.Model?.Endpoint.Host ?? _options.WorkerName} · 剩余 {_lesson.Remaining} 次" : "本机处理";
        if (!ShowInTaskbar)
        {
            SessionNote.Text = mode;
            return;
        }
        if (_dialogue.Active)
        {
            SessionNote.Text = mode + "　连续对话已开启 · 点击结束对话可关闭麦克风";
            return;
        }
        SessionNote.Text = mode + (_pauseKey ? "　Ctrl + Alt + G 暂停" : "　暂停快捷键不可用")
                                + (_micKey ? "" : "　语音快捷键不可用");
    }

    private void OnResult(Guide guide)
    {
        SetHint(guide);
        WhyButton.IsEnabled = ReadOnce.IsEnabled = true;
        bool shouldAnswer = _dialogue.AcceptReply();
        if (shouldAnswer || (!_dialogue.Active && _options.ReadAloud && !_speech.Listening && _lastRead != guide.Spoken))
        {
            _lastRead = guide.Spoken;
            _speech.Say(guide.Spoken);
        }
        KeepInView();
    }

    private void SetHint(Guide guide)
    {
        HintBackground.Opacity = 1;
        HintType.Text = guide.Kind switch
        {
            GuideKind.Step => "下一步",
            GuideKind.Diagnose => "故障排查",
            GuideKind.Done => "完成",
            GuideKind.Review => "请你确认",
            GuideKind.Explain => "解答",
            _ => "观察提示"
        };
        bool alert = guide.Kind is GuideKind.Diagnose or GuideKind.Review;
        HintType.Foreground = (Brush)FindResource(alert ? "Amber" : guide.Kind == GuideKind.Done ? "Good" : "Blue");
        HintBackground.Background = (Brush)FindResource(alert ? "AmberSurface" : guide.Kind == GuideKind.Done ? "GoodSurface" : "BlueLight");
        HintBackground.BorderBrush = (Brush)FindResource(alert ? "AmberBorder" : guide.Kind == GuideKind.Done ? "GoodBorder" : "BlueBorder");
        Headline.Text = guide.Title;
        Detail.Text = guide.Detail;
    }

    private void TogglePause(object sender, RoutedEventArgs e)
    {
        if (_lesson == null) return;
        if (_lesson.State == SessionState.Running) _lesson.Pause();
        else
        {
            if (_lesson.Remaining == 0 && sender != PauseButton)
            {
                ShowNotice("继续分析需要再次授权，请使用面板上的授权按钮。");
                return;
            }
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            PrepareLive();
            _lesson.Resume();
        }
    }

    private void ToggleFold(object sender, RoutedEventArgs e)
    {
        bool fold = GuideBody.Visibility == Visibility.Visible;
        if (fold && (_dialogue.Active || _speech.Listening)) { StopDialogue(); ShowNotice(""); }
        GuideBody.Visibility = fold ? Visibility.Collapsed : Visibility.Visible;
        FoldButton.Content = fold ? "\uE70D" : "\uE70E";
        FoldButton.ToolTip = fold ? "展开指导" : "折叠指导";
        KeepInView();
    }

    private void Recheck(object sender, RoutedEventArgs e)
    {
        _dialogue.Submitted();
        _speech.Stop();
        ShowNotice("");
        _lesson?.Recheck();
    }

    private void QuestionKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Return) return;
        e.Handled = true;
        Ask(sender, e);
    }

    private void Ask(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(Question.Text)) { Question.Focus(); return; }
        string question = Question.Text.Trim();
        Question.Clear();
        Submit(question);
    }

    private void Why(object sender, RoutedEventArgs e) =>
        Submit(_lesson?.Goal.Any(c => c is >= '\u3400' and <= '\u9fff') == true ? "为什么？" : "Why?");

    private void Submit(string text)
    {
        _dialogue.Submitted();
        _speech.Stop();
        ShowNotice("");
        LastQuestion.Text = "你问　" + text;
        LastQuestion.ToolTip = text;
        LastQuestion.Visibility = Visibility.Visible;
        _lastRead = "";
        _lesson?.Ask(text);
    }

    private void ToggleReadAloud(object sender, RoutedEventArgs e)
    {
        if (_dialogue.Active) { StopDialogue(); ShowNotice(""); }
        _options.ReadAloud = !_options.ReadAloud;
        SpeakToggle.Content = _options.ReadAloud ? "\uE767" : "\uE74F";
        SpeakToggle.Foreground = (Brush)FindResource(_options.ReadAloud ? "Blue" : "Subtle");
        SpeakToggle.ToolTip = _options.ReadAloud ? "关闭语音播报" : "开启语音播报";
        if (!_options.ReadAloud) _speech.Stop();
        else if (_lesson?.State == SessionState.Running && _lesson.Current is { } current) _speech.Say(current.Spoken);
    }

    private void SpeakOnce(object sender, RoutedEventArgs e)
    {
        if (_speech.Speaking || _dialogue.Active) { StopDialogue(); ShowNotice(""); }
        else if (_lesson?.Current is { } guide) _speech.Say(guide.Spoken);
    }

    private void ToggleDialogue(object sender, RoutedEventArgs e)
    {
        if (_dialogue.Active) { StopDialogue(); ShowNotice(""); return; }
        if (_lesson?.State != SessionState.Running) return;
        if (!_options.AutoAsk) { ShowNotice("连续对话需要先在设置中开启语音自动提问。"); return; }
        _speech.Stop();
        _dialogue.Start();
        DialogButton.Content = "结束对话";
        DialogButton.Foreground = (Brush)FindResource("Amber");
        UpdateNote();
        ToggleMic(sender, e);
    }

    private async void WaitForNextQuestion()
    {
        if (!_dialogue.Active) return;
        int ticket = _dialogue.Ticket;
        await Task.Delay(320);
        if (_lesson?.State != SessionState.Running || !_dialogue.Next(ticket)) return;
        ToggleMic(this, new());
    }

    private void StopDialogue()
    {
        _dialogue.Stop();
        _speech.Stop();
        DialogButton.Content = "连续对话";
        DialogButton.Foreground = (Brush)FindResource("Blue");
        UpdateNote();
    }

    private void ToggleMic(object sender, RoutedEventArgs e)
    {
        if (_speech.Listening) { StopDialogue(); ShowNotice(""); return; }
        if (_dialogue.Active && _dialogue.Phase != VoicePhase.Listening) _dialogue.Start();
        if (_lesson != null && GuideBody.Visibility == Visibility.Collapsed) ToggleFold(sender, e);
        ShowNotice("正在听… 再按麦克风可以取消。");
        _speech.Listen(_options.SpeechCulture, _options.Enhanced);
    }

    private void VoiceChanged()
    {
        bool listening = _speech.Listening;
        GoalMic.Content = AskMic.Content = listening ? "\uE71A" : "\uE720";
        GoalMic.Foreground = AskMic.Foreground = (Brush)FindResource(listening ? "Blue" : "Subtle");
        ReadOnce.Content = _speech.Speaking ? "停止朗读" : "朗读";
        if (_lesson?.State == SessionState.Running)
            Status.Text = listening ? "正在听…" : _practice == null ? "正在观察" : "本地练习中";
    }

    private void Heard(string text, float confidence)
    {
        bool unsure = confidence < .45f;
        if (unsure) StopDialogue();
        ShowNotice(unsure ? "识别把握较低，请核对文字。" : "");
        if (_lesson == null) { Goal.Text = text; Goal.CaretIndex = text.Length; return; }
        if (_lesson.State != SessionState.Running) return;
        switch (GuidancePolicy.Fold(text))
        {
            case "暂停指导": case "pauseguidance": _lesson.Pause(); return;
            case "停止指导": case "stopguidance": if (!unsure) { FinishSession(); return; } break;
            case "下一步": case "nextstep": if (!unsure) { Recheck(this, new()); return; } break;
        }
        Question.Text = text;
        Question.CaretIndex = text.Length;
        if (_options.AutoAsk && !unsure) Ask(this, new());
    }

    private void PracticeClosed(object? sender, EventArgs args)
    {
        _practice = null;
        FinishSession();
    }

    private void End(object sender, RoutedEventArgs e) => FinishSession();

    internal void FinishSession()
    {
        StopDialogue();
        if (_pauseKey) Native.UnregisterHotKey(_hwnd, 1);
        if (_micKey) Native.UnregisterHotKey(_hwnd, 2);
        _pauseKey = _micKey = false;
        _lesson?.Dispose();
        _lesson = null;
        if (_practice != null)
        {
            _practice.Closed -= PracticeClosed;
            _practice.Close();
            _practice = null;
        }
        _overlay.Clear();
        Topmost = false;
        Setup.Visibility = ConfigButton.Visibility = Visibility.Visible;
        SpeakToggle.Visibility = FoldButton.Visibility = Coaching.Visibility = Visibility.Collapsed;
        Goal.Clear();
        Question.Clear();
        ActiveGoal.Text = ScopeName.Text = Headline.Text = Detail.Text = _lastRead = "";
        ActiveGoal.ToolTip = null;
        LastQuestion.Text = "";
        LastQuestion.ToolTip = null;
        LastQuestion.Visibility = Visibility.Collapsed;
        Sources.ItemsSource = null;
        UpdateDisclosure();
        ShowNotice("");
        KeepInView();
    }

    protected override void OnClosed(EventArgs e)
    {
        Settings.CancelDownload();
        FinishSession();
        _speech.Dispose();
        _overlay.Close();
        base.OnClosed(e);
    }
}
