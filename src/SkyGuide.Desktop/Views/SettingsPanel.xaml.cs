using System.Windows;
using System.Windows.Controls;
using SkyGuide.Core;
using SkyGuide.Desktop.Platform;

namespace SkyGuide.Desktop.Views;

internal sealed class Preferences
{
    public VisionOptions? Model { get; init; }
    public GrounderPack.ModelFiles? Worker { get; init; }
    public string WorkerName => "本机 " + (Worker?.Alias == GrounderPack.Qwen.Alias ? "Qwen3-VL" : "GUI-Owl") +
        (Worker?.Vulkan == true ? " · Vulkan" : " · CPU");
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
        EngineChoice.ItemsSource = new[] { "本地指导 · 无需密钥", "图标增强 · 本机模型", "OpenAI 视觉模型",
            "兼容 Chat Completions 的模型", "自定义本机定位服务" };
        Address.TextChanged += (_, _) => Secret.Clear();
        GrounderChoice.ItemsSource = new[] { "GUI-Owl 1.5 · 2B", "Qwen3-VL · 2B" };
        GrounderChoice.SelectionChanged += (_, _) => ShowGrounder();
        UseVulkan.Click += (_, _) => ShowGrounder();
    }

    internal void Open(Preferences preferences)
    {
        EngineChoice.SelectedIndex = preferences.Worker != null ? 1 : preferences.Model == null ? 0 :
            preferences.Model.PointOnly ? 4 : preferences.Model.IsOpenAi ? 2 : 3;
        GrounderChoice.SelectedIndex = preferences.Worker?.Alias == GrounderPack.Qwen.Alias ? 1 : 0;
        UseVulkan.IsChecked = preferences.Worker?.Vulkan == true;
        ShowGrounder();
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
        bool builtin = EngineChoice.SelectedIndex == 1;
        bool point = EngineChoice.SelectedIndex == 4;
        LocalDescription.Visibility = local ? Visibility.Visible : Visibility.Collapsed;
        GrounderOptions.Visibility = builtin ? Visibility.Visible : Visibility.Collapsed;
        RemoteOptions.Visibility = local || builtin ? Visibility.Collapsed : Visibility.Visible;
        ChatNote.Visibility = Structured.Visibility = Images.Visibility = point ? Visibility.Collapsed : Visibility.Visible;
        PointNote.Visibility = point ? Visibility.Visible : Visibility.Collapsed;
        PreferLocal.Content = point ? "优先使用本地匹配，再请求定位" : "优先在本机处理常用步骤，追问再用模型";
        Secret.Clear();
        bool openai = EngineChoice.SelectedIndex == 2;
        Address.IsReadOnly = openai;
        Address.Text = openai ? VisionOptions.OpenAiEndpoint : "http://127.0.0.1:8080/v1/chat/completions";
        Model.Text = openai ? VisionOptions.OpenAiDefaultModel : point ? GrounderPack.Model : "local";
        Images.IsChecked = true;
    }

    private GrounderPack.ModelFiles SelectedWorker => (GrounderChoice.SelectedIndex == 1
        ? GrounderPack.Qwen : GrounderPack.Default) with { Vulkan = UseVulkan.IsChecked == true };

    private void ShowGrounder()
    {
        bool ready = GrounderPack.Available(GrounderPack.Folder, SelectedWorker);
        InstallGrounder.Content = ready ? "重新检查图标增强包" : "下载图标增强包（约 1.58 GB）";
        GrounderStatus.Text = ready ? "增强包已就绪，点「应用设置」启用。" : "无需密钥，下载可暂停后续传。";
    }

    private async void GetGrounder(object sender, RoutedEventArgs e)
    {
        if (_download != null) { _download.Cancel(); return; }
        var source = _download = new();
        GrounderChoice.IsEnabled = UseVulkan.IsEnabled = Install.IsEnabled = EngineChoice.IsEnabled = false;
        try
        {
            InstallGrounder.Content = "正在连接… 点击取消";
            GrounderStatus.Text = "下载完成后会校验三个文件的 SHA-256。";
            var progress = new Progress<int>(p =>
            {
                if (_download == source) InstallGrounder.Content = $"已下载 {p}% · 点击取消";
            });
            await GrounderPack.DownloadAsync(GrounderPack.Folder, SelectedWorker, progress, source.Token);
            ShowGrounder();
        }
        catch (OperationCanceledException) when (source.IsCancellationRequested)
        {
            InstallGrounder.Content = "继续下载图标增强包";
            GrounderStatus.Text = "下载已暂停。已收到的数据会保留在本机。";
        }
        catch (Exception)
        {
            InstallGrounder.Content = "重试下载图标增强包";
            GrounderStatus.Text = "下载或校验失败。请检查网络和可用空间后重试。";
        }
        finally
        {
            source.Dispose();
            _download = null;
            GrounderChoice.IsEnabled = UseVulkan.IsEnabled = Install.IsEnabled = EngineChoice.IsEnabled = true;
        }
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
        InstallGrounder.IsEnabled = EngineChoice.IsEnabled = false;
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
            InstallGrounder.IsEnabled = EngineChoice.IsEnabled = true;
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
        bool builtin = EngineChoice.SelectedIndex == 1;
        bool point = EngineChoice.SelectedIndex == 4;
        if (builtin && !GrounderPack.Available(GrounderPack.Folder, SelectedWorker))
        { Notice?.Invoke("请先下载图标增强包，或选择本地指导。"); return; }
        try
        {
            var preferences = new Preferences
            {
                Model = EngineChoice.SelectedIndex <= 1 ? null : new VisionOptions(Address.Text, Model.Text, Secret.Password,
                    point || Images.IsChecked == true, !point && Structured.IsChecked == true, point),
                Worker = builtin ? SelectedWorker : null,
                Ocr = OcrChoice.SelectedIndex <= 0 ? null : OcrChoice.SelectedItem as string,
                SpeechCulture = VoiceChoice.SelectedIndex <= 0 ? null : VoiceChoice.SelectedItem as string,
                Enhanced = VoiceChoice.SelectedItem as string == Pack,
                ReadAloud = ReadAloud.IsChecked == true,
                AutoAsk = AutoAsk.IsChecked == true,
                PreferLocal = builtin || PreferLocal.IsChecked == true
            };
            Secret.Clear();
            Closed?.Invoke(preferences);
        }
        catch (CoachException ex) { Notice?.Invoke(ex.Message); }
    }
}
