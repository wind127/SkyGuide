using System.Globalization;
using System.Speech.Recognition;
using System.Speech.Synthesis;
using System.Windows.Threading;
using SkyGuide.Core;

namespace SkyGuide.Desktop.Platform;

internal sealed class Speech(Dispatcher dispatcher) : IDisposable
{
    private SpeechRecognitionEngine? _listener;
    private SpeechSynthesizer? _speaker;
    private readonly NeuralSpeech _neural = new();
    private CancellationTokenSource? _recording;
    private int _generation;

    public bool Listening => _listener != null || _recording != null;
    public bool Speaking => _speaker != null;
    public event Action<string>? Hypothesis;
    public event Action<string, float>? Heard;
    public event Action<string>? Failure;
    public event Action? Changed;
    public event Action? FinishedSpeaking;

    public static RecognizerInfo[] Installed() => SpeechRecognitionEngine.InstalledRecognizers().ToArray();

    public static SpeechRecognitionEngine MakeRecognizer(RecognizerInfo info)
    {
        var engine = new SpeechRecognitionEngine(info)
        {
            InitialSilenceTimeout = TimeSpan.FromSeconds(10),
            BabbleTimeout = TimeSpan.FromSeconds(10),
            EndSilenceTimeout = TimeSpan.FromMilliseconds(600),
            EndSilenceTimeoutAmbiguous = TimeSpan.FromMilliseconds(1150)
        };
        try
        {
            engine.LoadGrammar(new DictationGrammar { Weight = .28f });
            string[] phrases = info.Culture.TwoLetterISOLanguageName switch
            {
                "zh" => ["打开设置", "打开文件", "下一步", "为什么", "再说一次", "怎么导出图片", "怎么打开深色模式", "检查网络连接", "暂停指导", "停止指导"],
                "en" => ["Open settings", "Open file", "Next step", "Why", "Repeat", "Export image", "Turn on dark mode", "Check connection", "Pause guidance", "Stop guidance"],
                _ => []
            };
            if (phrases.Length > 0)
            {
                var grammar = new GrammarBuilder { Culture = info.Culture };
                grammar.Append(new Choices(phrases));
                engine.LoadGrammar(new Grammar(grammar) { Priority = 10, Name = "SkyGuide" });
            }
            return engine;
        }
        catch
        {
            engine.Dispose();
            throw;
        }
    }

    public void Listen(string? culture, bool enhanced)
    {
        Stop();
        int turn = _generation;
        if (enhanced)
        {
            _recording = new();
            Changed?.Invoke();
            _ = ListenLocally(turn, _recording.Token);
            return;
        }
        try
        {
            var installed = Installed();
            var chosen = installed.FirstOrDefault(r => r.Culture.Name == culture)
                ?? installed.FirstOrDefault(r => r.Culture.TwoLetterISOLanguageName == CultureInfo.CurrentUICulture.TwoLetterISOLanguageName)
                ?? installed.FirstOrDefault();
            if (chosen == null) throw new CoachException("未找到 Windows 语音识别语言包，可以改用文字提问。");
            _listener = MakeRecognizer(chosen);
            _listener.SpeechHypothesized += (_, args) =>
            {
                string text = args.Result.Text;
                dispatcher.InvokeAsync(() => { if (turn == _generation) Hypothesis?.Invoke(text); });
            };
            _listener.RecognizeCompleted += (_, args) =>
            {
                var result = args.Cancelled || args.Error != null ? null : args.Result;
                dispatcher.InvokeAsync(() =>
                {
                    if (turn != _generation) return;
                    Stop();
                    if (result == null || string.IsNullOrWhiteSpace(result.Text))
                        Failure?.Invoke("没听清，请再说一次或输入文字。");
                    else Heard?.Invoke(result.Text, result.Confidence);
                });
            };
            _listener.SetInputToDefaultAudioDevice();
            _listener.RecognizeAsync(RecognizeMode.Single);
            Changed?.Invoke();
        }
        catch (Exception ex)
        {
            Stop();
            Failure?.Invoke(ex is CoachException ? ex.Message : "语音输入不可用。请检查麦克风权限、设备和系统语音识别语言包。");
        }
    }

    private async Task ListenLocally(int turn, CancellationToken token)
    {
        try
        {
            var audio = await NeuralSpeech.RecordAsync(token);
            token.ThrowIfCancellationRequested();
            Hypothesis?.Invoke("正在本机识别…");
            string text = await Task.Run(() => _neural.Transcribe(audio, Utterance.Rate, NeuralSpeech.DirectoryPath), token);
            if (turn != _generation) return;
            Stop();
            if (text.Length == 0) Failure?.Invoke("没有听到完整语音，请再说一次。");
            else Heard?.Invoke(text, float.NaN); // This recognizer exposes no calibrated confidence.
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception)
        {
            if (turn != _generation) return;
            Stop();
            Failure?.Invoke("本地增强识别不可用，请检查麦克风和语音包，或改用系统识别。");
        }
    }

    public static SpeechSynthesizer MakeSpeaker(bool english)
    {
        var speaker = new SpeechSynthesizer();
        var voice = speaker.GetInstalledVoices().FirstOrDefault(v =>
            v.Enabled && v.VoiceInfo.Culture.TwoLetterISOLanguageName == (english ? "en" : "zh"));
        if (voice != null) speaker.SelectVoice(voice.VoiceInfo.Name);
        return speaker;
    }

    public void Say(string text)
    {
        if (Listening || string.IsNullOrWhiteSpace(text)) return;
        Stop();
        int turn = _generation;
        try
        {
            _speaker = MakeSpeaker(!text.Any(c => c is >= '\u3400' and <= '\u9fff'));
            _speaker.SetOutputToDefaultAudioDevice();
            _speaker.SpeakCompleted += (_, args) => dispatcher.InvokeAsync(() =>
            {
                if (turn != _generation) return;
                Stop();
                if (args.Error != null) Failure?.Invoke("语音播报被中断，请检查音频设备。");
                else if (!args.Cancelled) FinishedSpeaking?.Invoke();
            });
            _speaker.SpeakAsync(text);
            Changed?.Invoke();
        }
        catch (Exception)
        {
            Stop();
            Failure?.Invoke("无法朗读，请检查 Windows 语音包和默认音频输出设备。");
        }
    }

    public void Stop()
    {
        _generation++;
        _recording?.Cancel();
        _recording?.Dispose();
        _recording = null;
        if (_listener != null)
        {
            using var listener = _listener;
            _listener = null;
            try { listener.RecognizeAsyncCancel(); }
            catch (InvalidOperationException) { }
        }
        if (_speaker != null)
        {
            using var speaker = _speaker;
            _speaker = null;
            try { speaker.SpeakAsyncCancelAll(); }
            catch (InvalidOperationException) { }
        }
        Changed?.Invoke();
    }

    public void Dispose()
    {
        Stop();
        _neural.Dispose();
    }
}
