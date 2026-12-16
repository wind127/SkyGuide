using System.Runtime.InteropServices;
using System.Text;

namespace SkyGuide.Desktop.Platform;

internal static class Native
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct Rect
    {
        public int Left, Top, Right, Bottom;
        public readonly Core.Box Bounds => new(Left, Top, Right - Left, Bottom - Top);
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct BitmapInfo
    {
        public uint Size;
        public int Width, Height;
        public ushort Planes, Bits;
        public uint Compression, ImageSize;
        public int XPels, YPels;
        public uint ColorsUsed, ColorsImportant;
    }

    public delegate bool EnumWindow(nint hwnd, nint data);
    public delegate bool EnumMonitor(nint display, nint dc, ref Rect area, nint data);

    [DllImport("user32.dll")]
    public static extern bool EnumWindows(EnumWindow proc, nint data);
    [DllImport("user32.dll")]
    public static extern bool EnumDisplayMonitors(nint dc, nint clip, EnumMonitor proc, nint data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetWindowText(nint hwnd, StringBuilder text, int max);
    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(nint hwnd, out Rect rect);
    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(nint hwnd, out uint processId);
    [DllImport("user32.dll")]
    public static extern nint GetForegroundWindow();
    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32.dll")]
    public static extern bool IsIconic(nint hwnd);
    [DllImport("dwmapi.dll")]
    public static extern int DwmGetWindowAttribute(nint hwnd, int attr, out int value, int size);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    public static extern nint GetWindowLong(nint hwnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    public static extern nint SetWindowLong(nint hwnd, int index, nint value);
    [DllImport("user32.dll")]
    public static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")]
    public static extern bool SetWindowDisplayAffinity(nint hwnd, uint affinity);
    [DllImport("user32.dll")]
    public static extern bool RegisterHotKey(nint hwnd, int id, uint modifiers, uint vk);
    [DllImport("user32.dll")]
    public static extern bool UnregisterHotKey(nint hwnd, int id);

    [DllImport("user32.dll")]
    public static extern bool PrintWindow(nint hwnd, nint dc, uint flags);
    [DllImport("user32.dll")]
    public static extern nint GetDC(nint hwnd);
    [DllImport("user32.dll")]
    public static extern int ReleaseDC(nint hwnd, nint dc);
    [DllImport("gdi32.dll")]
    public static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32.dll")]
    public static extern bool DeleteDC(nint dc);
    [DllImport("gdi32.dll")]
    public static extern nint CreateDIBSection(nint dc, ref BitmapInfo info, uint usage, out nint pixels, nint section, uint offset);
    [DllImport("gdi32.dll")]
    public static extern nint SelectObject(nint dc, nint obj);
    [DllImport("gdi32.dll")]
    public static extern bool DeleteObject(nint obj);
    [DllImport("gdi32.dll")]
    public static extern bool GdiFlush();
    [DllImport("gdi32.dll")]
    public static extern int SetStretchBltMode(nint dc, int mode);
    [DllImport("gdi32.dll")]
    public static extern bool StretchBlt(nint dest, int x, int y, int width, int height,
        nint source, int sx, int sy, int sourceWidth, int sourceHeight, uint rop);
}
