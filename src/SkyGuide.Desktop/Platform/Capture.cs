using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SkyGuide.Core;

namespace SkyGuide.Desktop.Platform;

internal sealed record Pixels(int Width, int Height, byte[] Bgra)
{
    public FrameSignal Signal { get; } = new(Bgra, Width, Height);

    public BitmapSource Bitmap()
    {
        var source = BitmapSource.Create(Width, Height, 96, 96, PixelFormats.Bgr32, null, Bgra, Width * 4);
        source.Freeze();
        return source;
    }

    public byte[] Jpeg()
    {
        var encoder = new JpegBitmapEncoder { QualityLevel = 83 };
        encoder.Frames.Add(BitmapFrame.Create(Bitmap()));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    public static Pixels From(BitmapSource bitmap)
    {
        var raw = new FormatConvertedBitmap(bitmap, PixelFormats.Bgr32, null, 0);
        byte[] pixels = new byte[raw.PixelWidth * raw.PixelHeight * 4];
        raw.CopyPixels(pixels, raw.PixelWidth * 4, 0);
        return new(raw.PixelWidth, raw.PixelHeight, pixels);
    }
}

internal static class Capture
{
    // PrintWindow is synchronous and an external process can stall. Never queue unbounded calls.
    private static readonly SemaphoreSlim Slot = new(1, 1);

    public static async Task<Pixels> ReadAsync(Surface surface, Box expected, CancellationToken ct)
    {
        if (!await Slot.WaitAsync(TimeSpan.FromSeconds(1), ct))
            throw new CoachException("上一次窗口采集还没有响应。请等待该软件恢复。");
        var read = Task.Run(() =>
        {
            try
            {
                ct.ThrowIfCancellationRequested();
                if (!surface.TryGetArea(out var area) || area != expected)
                    throw new CoachException("窗口大小或位置已改变，请稳定窗口后继续。");
                return Read(surface, area);
            }
            finally { Slot.Release(); }
        });
        try { return await read.WaitAsync(TimeSpan.FromSeconds(3), ct); }
        catch (TimeoutException) { throw new CoachException("这个窗口没有响应采集请求。请在软件恢复后继续。"); }
    }

    private static Pixels Read(Surface surface, Box area)
    {
        int w = (int)area.Width, h = (int)area.Height;
        double scale = Math.Min(1, 1920.0 / Math.Max(w, h));
        int sw = Math.Max(1, (int)Math.Round(w * scale)), sh = Math.Max(1, (int)Math.Round(h * scale));
        using var output = new Dib(sw, sh);
        if (surface.Kind == SurfaceKind.Display)
        {
            nint desktop = Native.GetDC(0);
            if (desktop == 0) throw Unavailable();
            try { output.Copy(desktop, (int)area.X, (int)area.Y, w, h); }
            finally { Native.ReleaseDC(0, desktop); }
        }
        else
        {
            // A failed window capture is never silently widened to the display.
            using var full = scale < 1 ? new Dib(w, h) : null;
            if (!Native.PrintWindow(surface.Handle, (full ?? output).DC, 2)) throw Unavailable();
            if (full != null) output.Copy(full.DC, 0, 0, w, h);
        }
        return output.Read();
    }

    private static CoachException Unavailable() =>
        new("无法读取所选画面。可以重新选择窗口，或在确认隐私后选择显示器。");

    private sealed class Dib : IDisposable
    {
        private readonly nint _bitmap, _before, _pixels;
        private readonly int _width, _height;
        public nint DC { get; }

        public Dib(int width, int height)
        {
            _width = width;
            _height = height;
            DC = Native.CreateCompatibleDC(0);
            if (DC == 0) throw Unavailable();
            var info = new Native.BitmapInfo
            {
                Size = (uint)Marshal.SizeOf<Native.BitmapInfo>(), Width = width, Height = -height, Planes = 1, Bits = 32
            };
            _bitmap = Native.CreateDIBSection(DC, ref info, 0, out _pixels, 0, 0);
            if (_bitmap != 0) _before = Native.SelectObject(DC, _bitmap);
            if (_before == 0 || _before == -1)
            {
                Dispose();
                throw Unavailable();
            }
        }

        public void Copy(nint source, int x, int y, int w, int h)
        {
            Native.SetStretchBltMode(DC, 4);
            if (!Native.StretchBlt(DC, 0, 0, _width, _height, source, x, y, w, h, 0x00CC0020))
                throw Unavailable();
        }

        public Pixels Read()
        {
            Native.GdiFlush();
            var data = new byte[_width * _height * 4];
            Marshal.Copy(_pixels, data, 0, data.Length);
            return new(_width, _height, data);
        }

        public void Dispose()
        {
            if (_before != 0 && _before != -1) Native.SelectObject(DC, _before);
            if (_bitmap != 0) Native.DeleteObject(_bitmap);
            Native.DeleteDC(DC);
        }
    }
}
