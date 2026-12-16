using System.Windows;
using System.Windows.Controls;
using SkyGuide.Core;
using SkyGuide.Desktop.Platform;

namespace SkyGuide.Desktop.Views;

internal sealed class Preferences
{
    public VisionOptions? Model { get; init; }
    public string? Ocr { get; init; }
    public string? SpeechCulture { get; init; }
    public bool Enhanced { get; init; }
    public bool ReadAloud { get; set; }
    public bool AutoAsk { get; init; } = true;
    public bool PreferLocal { get; init; } = true;
}

public partial class SettingsPanel : UserControl
{
    private const string Pack = "增强中文";
    private const string Default = "跟随系统";
    private CancellationTokenSource? _download;
    internal event Action<Preferences?>? Closed;
    internal event Action<string>? Notice;

    public SettingsPanel()
    {
        InitializeComponent();
        EngineChoice.ItemsSource = new[] { "本地指导 · 无需密钥", "OpenAI 视觉模型", "本机或兼容 Chat Completions 的模型" };
        Address.TextChanged += (_, _) => Secret.Clear();
    }

    internal void Open(Preferences preferences)
    {
        EngineChoice.SelectedIndex = preferences.Model == null ? 0 : preferences.Model.IsOpenAi ? 1 : 2;
        if (preferences.Model is { } model)
        {
            Address.Text = model.Endpoint.AbsoluteUri;
            Model.Text = model.Model;
            Secret.Password = model.Key;
            Images.IsChecked = model.SendImage;
            Structured.IsChecked = model.Structured;
        }
        OcrChoice.Items.Clear();
        OcrChoice.Items.Add(LocalReader.Installed ? LocalReader.EnhancedName : Default);
        VoiceChoice.Items.Clear();
        VoiceChoice.Items.Add(Default);
        try { foreach (var code in ScreenReader.Languages) OcrChoice.Items.Add(code); }
        catch (Exception) { Notice?.Invoke("Windows 文字识别不可用。"); }
        try { foreach (var engine in Speech.Installed()) VoiceChoice.Items.Add(engine.Culture.Name); }
        catch (Exception) { Notice?.Invoke("系统语音识别不可用，可下载增强包。"); }
        OcrChoice.SelectedItem = preferences.Ocr ?? OcrChoice.Items[0];
        if (OcrChoice.SelectedIndex < 0) OcrChoice.SelectedIndex = 0;
        ReadAloud.IsChecked = preferences.ReadAloud;
        AutoAsk.IsChecked = preferences.AutoAsk;
        PreferLocal.IsChecked = preferences.PreferLocal;
        ShowPack();
        VoiceChoice.SelectedItem = preferences.Enhanced && NeuralSpeech.Installed ? Pack : preferences.SpeechCulture ?? Default;
        if (VoiceChoice.SelectedIndex < 0) VoiceChoice.SelectedIndex = 0;
    }

    private void SelectEngine(object sender, SelectionChangedEventArgs e)
    {
        bool local = EngineChoice.SelectedIndex == 0;
        LocalDescription.Visibility = local ? Visibility.Visible : Visibility.Collapsed;
        RemoteOptions.Visibility = local ? Visibility.Collapsed : Visibility.Visible;
        Secret.Clear();
        bool openai = EngineChoice.SelectedIndex == 1;
        Address.IsReadOnly = openai;
        Address.Text = openai ? VisionOptions.OpenAiEndpoint : "http://127.0.0.1:8080/v1/chat/completions";
        Model.Text = openai ? VisionOptions.OpenAiDefaultModel : "local";
        Images.IsChecked = true;
    }

    private void ShowPack()
    {
        if (NeuralSpeech.Installed && !VoiceChoice.Items.Contains(Pack)) VoiceChoice.Items.Add(Pack);
        Install.Content = NeuralSpeech.Installed ? "重新下载增强语音包（约 82 MB）" : "从 Hugging Face 下载增强语音包（约 82 MB）";
    }

    private async void GetVoicePack(object sender, RoutedEventArgs e)
    {
        if (_download != null) { _download.Cancel(); return; }
        var source = _download = new();
        try
        {
            Install.Content = "正在连接… 点击取消";
            var progress = new Progress<int>(p =>
            {
                if (_download == source) Install.Content = $"已下载 {p}% · 点击取消";
            });
            await NeuralSpeech.InstallAsync(progress, source.Token);
            ShowPack();
            VoiceChoice.SelectedItem = Pack;
            PackNote.Text = "本地语音包已通过校验。点击应用设置启用。";
        }
        catch (OperationCanceledException) when (source.IsCancellationRequested)
        {
            PackNote.Text = "下载已取消。再次点击可尝试续传，系统识别仍然可用。";
        }
        catch (Exception)
        {
            PackNote.Text = "下载或校验失败，请检查网络后重试。";
        }
        finally
        {
            source.Dispose();
            _download = null;
            ShowPack();
        }
    }

    internal void CancelDownload() => _download?.Cancel();

    private void Cancel(object sender, RoutedEventArgs e)
    {
        CancelDownload();
        Secret.Clear();
        Closed?.Invoke(null);
    }

    private void Apply(object sender, RoutedEventArgs e)
    {
        if (_download != null) { Notice?.Invoke("请等待下载完成，或点击下载进度取消。"); return; }
        try
        {
            var preferences = new Preferences
            {
                Model = EngineChoice.SelectedIndex == 0 ? null : new VisionOptions(Address.Text, Model.Text, Secret.Password,
                    Images.IsChecked == true, Structured.IsChecked == true),
                Ocr = OcrChoice.SelectedIndex <= 0 ? null : OcrChoice.SelectedItem as string,
                SpeechCulture = VoiceChoice.SelectedIndex <= 0 ? null : VoiceChoice.SelectedItem as string,
                Enhanced = VoiceChoice.SelectedItem as string == Pack,
                ReadAloud = ReadAloud.IsChecked == true,
                AutoAsk = AutoAsk.IsChecked == true,
                PreferLocal = PreferLocal.IsChecked == true
            };
            Secret.Clear();
            Closed?.Invoke(preferences);
        }
        catch (CoachException ex) { Notice?.Invoke(ex.Message); }
    }
}
