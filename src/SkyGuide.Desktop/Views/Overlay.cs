using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using SkyGuide.Core;
using SkyGuide.Desktop.Platform;

namespace SkyGuide.Desktop.Views;

internal sealed class Overlay : Window
{
    private readonly GuideInk _ink = new();
    private nint _hwnd;
    public bool Excluded { get; private set; }

    public Overlay()
    {
        Title = "SkyGuide annotation";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowActivated = false;
        ShowInTaskbar = false;
        Focusable = false;
        IsHitTestVisible = false;
        Width = Height = 1;
        Content = _ink;
        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            // WS_EX_NOACTIVATE | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW on a layered window.
            const int flags = 0x08000000 | 0x20 | 0x80;
            Native.SetWindowLong(_hwnd, -20, Native.GetWindowLong(_hwnd, -20) | flags);
            Excluded = Native.SetWindowDisplayAffinity(_hwnd, 0x11);
            HwndSource.FromHwnd(_hwnd)?.AddHook(Transparent);
        };
    }

    private static nint Transparent(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message != 0x84) return 0;
        handled = true;
        return -1; // HTTRANSPARENT
    }

    public void Present(Box area, Guide guide, Box? panel, bool requireExclusion)
    {
        if (guide.Target is not { IsUnit: true } || !area.IsValid)
        {
            Clear();
            return;
        }
        if (!IsVisible) Show();
        if (requireExclusion && !Excluded)
        {
            Clear();
            return;
        }
        Native.SetWindowPos(_hwnd, -1, (int)area.X, (int)area.Y, (int)area.Width, (int)area.Height, 0x0010);
        var dpi = VisualTreeHelper.GetDpi(this);
        var logical = new Box(0, 0, area.Width / dpi.DpiScaleX, area.Height / dpi.DpiScaleY);
        _ink.Set(guide, panel?.RelativeTo(area).MapTo(logical));
    }

    public void Clear()
    {
        _ink.Set(null, null);
        if (IsVisible) Hide();
    }
}
