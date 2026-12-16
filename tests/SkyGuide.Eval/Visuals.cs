using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using SkyGuide.Core;
using SkyGuide.Desktop.Platform;
using SkyGuide.Desktop.Views;

namespace SkyGuide.Eval;

internal static class Visuals
{
    public static async Task Offscreen(Window window)
    {
        window.ShowInTaskbar = false;
        window.ShowActivated = false;
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = -21000;
        window.Top = -20000;
        window.Opacity = 0;
        window.Show();
        await Layout();
        var hwnd = new WindowInteropHelper(window).Handle;
        Native.SetWindowPos(hwnd, 0, -21000, -20000, 0, 0, 0x15);
        if (!Native.GetWindowRect(hwnd, out var r) || r.Right > -10000)
            throw new InvalidOperationException("Could not place test window off-screen.");
        window.Opacity = 1;
        await Layout();
    }

    public static async Task Layout()
    {
        await Application.Current.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        await Task.Delay(55);
    }

    public static RenderTargetBitmap Render(FrameworkElement visual, double scale = 1)
    {
        visual.UpdateLayout();
        var bmp = new RenderTargetBitmap((int)Math.Ceiling(visual.ActualWidth * scale),
            (int)Math.Ceiling(visual.ActualHeight * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bmp.Render(visual);
        return bmp;
    }

    public static void Png(string folder, string name, BitmapSource bitmap)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(Path.Combine(folder, name + ".png"));
        encoder.Save(file);
    }

    public static RenderTargetBitmap WithGuide(BitmapSource background, Guide guide, double scale = 1)
    {
        double w = background.PixelWidth / scale, h = background.PixelHeight / scale;
        var frame = new Grid { Width = w, Height = h };
        frame.Children.Add(new Image { Source = background, Stretch = Stretch.Fill });
        var ink = new GuideInk();
        ink.Set(guide, null);
        frame.Children.Add(ink);
        frame.Measure(new(w, h));
        frame.Arrange(new(0, 0, w, h));
        return Render(frame, scale);
    }

    public static void Click(Button button)
    {
        if (!button.IsEnabled || !button.IsVisible) throw new InvalidOperationException("Unavailable practice button " + button.Name);
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, button));
    }

    public static Surface SurfaceOf(Window window) => new(SurfaceKind.Window, "Fixture",
        new WindowInteropHelper(window).Handle, (uint)Environment.ProcessId);
}
