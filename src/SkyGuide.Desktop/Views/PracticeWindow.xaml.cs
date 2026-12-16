using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SkyGuide.Core;
using SkyGuide.Desktop.Platform;
using Label = SkyGuide.Core.Label;

namespace SkyGuide.Desktop.Views;

internal enum Exercise { Export, Network, Theme }

public partial class PracticeWindow : Window
{
    private readonly Exercise _exercise;
    private string _format = "";
    public string Goal => _exercise switch
    {
        Exercise.Network => "排查连接失败，恢复同步",
        Exercise.Theme => "把画布切换成深色模式",
        _ => "把这张插画导出为 PNG"
    };
    internal event Action? Updated;

    internal PracticeWindow(Exercise exercise)
    {
        _exercise = exercise;
        InitializeComponent();
        if (exercise == Exercise.Theme)
        {
            SettingsButton.Width = 42;
            SettingsButton.Padding = new(4);
            SettingsButton.Content = new TextBlock
            {
                FontFamily = new FontFamily("Segoe MDL2 Assets"), Text = "\uE713",
                FontSize = 19, FontWeight = FontWeights.Normal
            };
            SettingsButton.ToolTip = "设置";
            System.Windows.Automation.AutomationProperties.SetName(SettingsButton, "设置");
        }
        Reset(this, new());
    }

    private void Reset(object sender, RoutedEventArgs e)
    {
        Page.Background = (Brush)FindResource("Canvas");
        NetworkBox.Visibility = _exercise == Exercise.Network ? Visibility.Visible : Visibility.Collapsed;
        SettingsButton.IsEnabled = ExportButton.IsEnabled = _exercise != Exercise.Network;
        Sheet.Visibility = DoneBar.Visibility = Visibility.Collapsed;
        Updated?.Invoke();
    }

    private void ShowPanel(string title, StackPanel panel)
    {
        DoneBar.Visibility = Visibility.Collapsed;
        Sheet.Visibility = Visibility.Visible;
        SheetTitle.Text = title;
        foreach (var candidate in new[] { FormatBox, SettingsBox, AppearanceBox })
            candidate.Visibility = candidate == panel ? Visibility.Visible : Visibility.Collapsed;
        Updated?.Invoke();
    }

    private void Dismiss(object sender, RoutedEventArgs e)
    {
        Sheet.Visibility = Visibility.Collapsed;
        Updated?.Invoke();
    }

    private void Export(object sender, RoutedEventArgs e)
    {
        Save.IsEnabled = false;
        Save.Content = "确认格式";
        FileName.Text = "请选择上方的图片格式";
        Png.Background = Jpg.Background = (Brush)FindResource("Canvas");
        ShowPanel("导出选项", FormatBox);
    }

    private void ChooseFormat(object sender, RoutedEventArgs e)
    {
        _format = sender == Png ? "PNG" : "JPG";
        Png.Background = Jpg.Background = (Brush)FindResource("Canvas");
        ((Button)sender).Background = (Brush)FindResource("BlueLight");
        Save.IsEnabled = true;
        Save.Content = "导出为 " + _format;
        FileName.Text = "晴空与湖." + _format.ToLowerInvariant() + "    800 × 500";
        Updated?.Invoke();
    }

    private void FinishExport(object sender, RoutedEventArgs e) =>
        Done("导出成功", "晴空与湖." + _format.ToLowerInvariant() + " · 演练完成，没有生成实际文件");

    private void Configure(object sender, RoutedEventArgs e) => ShowPanel("画布设置", SettingsBox);
    private void Appearance(object sender, RoutedEventArgs e) => ShowPanel("外观偏好", AppearanceBox);

    private void Dark(object sender, RoutedEventArgs e)
    {
        Page.Background = (Brush)FindResource("Ink");
        Done("已启用深色模式", "画布周围的背景已变暗。");
    }

    private void Light(object sender, RoutedEventArgs e)
    {
        Page.Background = (Brush)FindResource("Canvas");
        Done("已启用浅色模式", "可以重新打开设置更改外观。");
    }

    private void Reconnect(object sender, RoutedEventArgs e) => Done("同步完成", "已模拟恢复连接，画布可以继续使用。");

    private void Done(string title, string detail)
    {
        Sheet.Visibility = NetworkBox.Visibility = Visibility.Collapsed;
        DoneBar.Visibility = Visibility.Visible;
        DoneText.Text = title;
        DoneDetail.Text = detail;
        SettingsButton.IsEnabled = ExportButton.IsEnabled = true;
        Updated?.Invoke();
    }

    internal Box ContentArea()
    {
        var p = Page.PointToScreen(new(0, 0));
        var d = VisualTreeHelper.GetDpi(Page);
        return new(p.X, p.Y, Math.Round(Page.ActualWidth * d.DpiScaleX), Math.Round(Page.ActualHeight * d.DpiScaleY));
    }

    // Read visible text and geometry from our own practice surface. The planner never sees exercise IDs or events.
    internal IReadOnlyList<Label> ReadLabels()
    {
        Page.UpdateLayout();
        var found = new List<Label>();
        void Read(DependencyObject node)
        {
            if (node is FrameworkElement e)
            {
                if (e.Visibility != Visibility.Visible || !e.IsEnabled) return;
                if (e is Button { Content: not string }) return; // Symbol-only button. Find it from pixels.
                string? text = e switch { Button button => button.Content as string, TextBlock t => t.Text, _ => null };
                if (text != null && !string.IsNullOrWhiteSpace(text))
                {
                    var point = e.TranslatePoint(default, Page);
                    var box = new Box(point.X, point.Y, e.ActualWidth, e.ActualHeight)
                        .RelativeTo(new(0, 0, Page.ActualWidth, Page.ActualHeight));
                    if (box.IsUnit) found.Add(new(text, box));
                    return;
                }
            }
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++) Read(VisualTreeHelper.GetChild(node, i));
        }
        Read(Page);
        return found;
    }

    internal Pixels RenderPractice()
    {
        Page.UpdateLayout();
        var bitmap = new RenderTargetBitmap((int)Page.ActualWidth, (int)Page.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(Page);
        return Pixels.From(bitmap);
    }
}
