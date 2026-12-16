using System.Text;
using SkyGuide.Core;

namespace SkyGuide.Desktop.Platform;

internal enum SurfaceKind { Window, Display, Practice }

internal sealed record Surface(SurfaceKind Kind, string Name, nint Handle, uint ProcessId, Box FixedArea = default)
{
    public override string ToString() => Name;

    public bool TryGetArea(out Box bounds)
    {
        bounds = default;
        if (Kind == SurfaceKind.Display)
        {
            if (!Displays().Any(m => m.Handle == Handle && m.FixedArea == FixedArea)) return false;
            bounds = FixedArea;
            return true;
        }
        if (!Native.IsWindowVisible(Handle) || Native.IsIconic(Handle)
            || Native.GetWindowThreadProcessId(Handle, out uint pid) == 0 || pid != ProcessId
            || !Native.GetWindowRect(Handle, out var rect) || IsCloaked(Handle)) return false;
        bounds = rect.Bounds;
        return bounds is { Width: >= 48, Height: >= 40 } && bounds.Area <= 34000000;
    }

    public bool CanShow()
    {
        if (Kind == SurfaceKind.Display) return true;
        var foreground = Native.GetForegroundWindow();
        if (foreground == Handle) return true;
        Native.GetWindowThreadProcessId(foreground, out var pid);
        return pid == Environment.ProcessId;
    }

    private static bool IsCloaked(nint hwnd) =>
        Native.DwmGetWindowAttribute(hwnd, 14, out int cloaked, sizeof(int)) == 0 && cloaked != 0;

    public static List<Surface> Windows()
    {
        var result = new List<Surface>();
        Native.EnumWindows((hwnd, data) =>
        {
            Native.GetWindowThreadProcessId(hwnd, out var pid);
            if (pid == Environment.ProcessId || !Native.IsWindowVisible(hwnd) || Native.IsIconic(hwnd)
                || (Native.GetWindowLong(hwnd, -20) & 0x80) != 0 || IsCloaked(hwnd)) return true;
            var title = new StringBuilder(220);
            if (Native.GetWindowText(hwnd, title, title.Capacity) == 0 || string.IsNullOrWhiteSpace(title.ToString()))
                return true;
            var surface = new Surface(SurfaceKind.Window, title.ToString(), hwnd, pid);
            if (surface.TryGetArea(out _)) result.Add(surface);
            return true;
        }, 0);
        return result;
    }

    public static List<Surface> Displays()
    {
        var result = new List<Surface>();
        Native.EnumDisplayMonitors(0, 0, (nint display, nint _, ref Native.Rect rect, nint _) =>
        {
            var area = rect.Bounds;
            if (area.IsValid && area.Area <= 34000000)
                result.Add(new(SurfaceKind.Display, $"显示器 {result.Count + 1}   {area.Width} × {area.Height}", display, 0, area));
            return true;
        }, 0);
        return result;
    }
}
