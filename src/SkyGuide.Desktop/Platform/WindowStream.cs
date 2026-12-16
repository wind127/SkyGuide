using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SkyGuide.Core;
using Windows.Graphics;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Graphics.Imaging;
using WinRT;

namespace SkyGuide.Desktop.Platform;

/// <summary>Windows Graphics Capture for one HWND. Only the newest available frame is consumed.</summary>
internal sealed class WindowStream : IDisposable
{
    private const DirectXPixelFormat Format = DirectXPixelFormat.B8G8R8A8UIntNormalized;
    private readonly IDirect3DDevice _device;
    private readonly Direct3D11CaptureFramePool _pool;
    private readonly GraphicsCaptureSession _session;
    private SizeInt32 _size;
    private Pixels? _last;
    private volatile bool _closed;
    private readonly Stopwatch _initial = new();

    public WindowStream(nint handle)
    {
        if (!GraphicsCaptureSession.IsSupported()) throw new NotSupportedException();
        var item = CreateItem(handle);
        _size = item.Size;
        CheckSize(_size);
        _device = MakeDevice();
        try
        {
            _pool = Direct3D11CaptureFramePool.CreateFreeThreaded(_device, Format, 2, _size);
            _session = _pool.CreateCaptureSession(item);
            _session.IsCursorCaptureEnabled = false;
            _session.StartCapture();
            // Device and frame-pool creation can be slow on a cold GPU. Count only time
            // when the session can actually deliver frames towards the fallback deadline.
            _initial.Restart();
        }
        catch
        {
            _session?.Dispose();
            _pool?.Dispose();
            _device.Dispose();
            throw;
        }
    }

    private static void CheckSize(SizeInt32 size)
    {
        if (size.Width < 1 || size.Height < 1 || (long)size.Width * size.Height > 34000000)
            throw new InvalidOperationException("Invalid capture dimensions.");
    }

    public async Task<Pixels?> ReadAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        ObjectDisposedException.ThrowIf(_closed, this);
        var candidate = _pool.TryGetNextFrame();
        if (candidate == null)
        {
            if (_last == null && _initial.Elapsed > TimeSpan.FromSeconds(2)) throw new TimeoutException();
            return _last;
        }
        var newer = _pool.TryGetNextFrame();
        if (newer != null)
        {
            candidate.Dispose();
            candidate = newer;
        }
        var size = candidate.ContentSize;
        if (_size.Width != size.Width || _size.Height != size.Height)
        {
            candidate.Dispose();
            CheckSize(size);
            _pool.Recreate(_device, Format, 2, size);
            _size = size;
            _last = null;
            _initial.Restart();
            return null;
        }
        using (candidate)
        // Copying and scaling a high-DPI surface should not block the WPF dispatcher.
        using (var bitmap = await SoftwareBitmap.CreateCopyFromSurfaceAsync(candidate.Surface, BitmapAlphaMode.Ignore)
            .AsTask(ct).ConfigureAwait(false))
        {
            ct.ThrowIfCancellationRequested();
            if (_closed) return null;
            var data = new byte[checked(size.Width * size.Height * 4)];
            bitmap.CopyToBuffer(data.AsBuffer());
            ct.ThrowIfCancellationRequested();
            if (_closed) return null;
            if (Math.Max(size.Width, size.Height) <= 1920)
                _last = new(size.Width, size.Height, data);
            else
            {
                var scale = 1920.0 / Math.Max(size.Width, size.Height);
                var source = BitmapSource.Create(size.Width, size.Height, 96, 96, PixelFormats.Bgr32, null, data, size.Width * 4);
                _last = Pixels.From(new TransformedBitmap(source, new ScaleTransform(scale, scale)));
            }
            return _last;
        }
    }

    public static Box MatchBounds(nint hwnd, Box outer, Pixels frame)
    {
        // Extended bounds omit invisible resize borders. Use the shape matching the actual captured surface.
        if (DwmGetWindowAttribute(hwnd, 9, out var rect, Marshal.SizeOf<Native.Rect>()) != 0 ||
            !rect.Bounds.IsValid) return outer;
        double Error(Box region) => Math.Abs(frame.Width / (double)frame.Height - region.Width / region.Height);
        return Error(rect.Bounds) < Error(outer) ? rect.Bounds : outer;
    }

    public void Dispose()
    {
        if (_closed) return;
        _closed = true;
        _last = null;
        _session.Dispose();
        _pool.Dispose();
        _device.Dispose();
    }

    private static GraphicsCaptureItem CreateItem(nint hwnd)
    {
        var factory = GraphicsCaptureItem.As<ICaptureInterop>();
        var iid = new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760");
        var ptr = factory.CreateForWindow(hwnd, ref iid);
        try { return MarshalInterface<GraphicsCaptureItem>.FromAbi(ptr); }
        finally { Marshal.Release(ptr); }
    }

    private static IDirect3DDevice MakeDevice()
    {
        // D3D11_CREATE_DEVICE_BGRA_SUPPORT, hardware adapter with a WARP fallback.
        int Create(uint kind, out nint device) =>
            D3D11CreateDevice(0, kind, 0, 0x20, 0, 0, 7, out device, 0, 0);
        if (Create(1, out var d3d) < 0) Marshal.ThrowExceptionForHR(Create(5, out d3d));
        try
        {
            var dxgiId = new Guid("54EC77FA-1377-44E6-8C32-88FD5F44C84C");
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(d3d, in dxgiId, out var dxgi));
            try
            {
                Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(dxgi, out var winrt));
                try { return MarshalInterface<IDirect3DDevice>.FromAbi(winrt); }
                finally { Marshal.Release(winrt); }
            }
            finally { Marshal.Release(dxgi); }
        }
        finally { Marshal.Release(d3d); }
    }

    [ComImport, Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ICaptureInterop
    {
        nint CreateForWindow(nint window, ref Guid iid);
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(nint hwnd, int attr, out Native.Rect value, int size);

    [DllImport("d3d11.dll")]
    private static extern int D3D11CreateDevice(nint adapter, uint driverType, nint software, uint flags,
        nint levels, uint count, uint sdkVersion, out nint device, nint featureLevel, nint context);

    [DllImport("d3d11.dll")]
    private static extern int CreateDirect3D11DeviceFromDXGIDevice(nint dxgi, out nint device);
}
