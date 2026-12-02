using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using WinRT;

namespace Translato.Native;

public static unsafe class WindowCapture
{
    private static readonly object Gate = new();
    private static IntPtr _device, _context;
    private static IDirect3DDevice? _winrtDevice;
    private static bool _failed, _accessAsked;

    private static IntPtr _hwnd;
    private static GraphicsCaptureItem? _item;
    private static Direct3D11CaptureFramePool? _pool;
    private static GraphicsCaptureSession? _session;
    private static Direct3D11CaptureFrame? _latest;
    private static Windows.Graphics.SizeInt32 _poolSize;
    private static DateTime _lastUse;
    private static readonly ManualResetEventSlim FrameReady = new(false);

    private static readonly Guid IidDxgiDevice = new("54ec77fa-1377-44e6-8c32-88fd5f44c84c");
    private static readonly Guid IidTexture2D = new("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
    private static readonly Guid IidItemInterop = new("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356");
    private static readonly Guid IidCaptureItem = new("79C3F95B-31F7-4EC2-A464-632EF5D30760");
    private static readonly Guid IidDxgiAccess = new("A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1");

    [DllImport("d3d11.dll")]
    private static extern int D3D11CreateDevice(IntPtr adapter, int driverType, IntPtr software, uint flags, IntPtr levels, uint count, uint sdk, out IntPtr device, out int level, out IntPtr context);

    [DllImport("d3d11.dll")]
    private static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgiDevice, out IntPtr graphicsDevice);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out RECT value, int size);

    [StructLayout(LayoutKind.Sequential)]
    private struct TextureDesc
    {
        public uint Width, Height, MipLevels, ArraySize, Format, SampleCount, SampleQuality, Usage, BindFlags, CpuAccess, Misc;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Mapped
    {
        public IntPtr Data;
        public uint RowPitch, DepthPitch;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Box
    {
        public uint Left, Top, Front, Right, Bottom, Back;
    }

    private static void** Vt(IntPtr p) => *(void***)p;

    private static void Release(IntPtr p)
    {
        if (p != IntPtr.Zero) ((delegate* unmanaged[Stdcall]<IntPtr, uint>)Vt(p)[2])(p);
    }

    private static IntPtr Query(IntPtr p, Guid iid)
    {
        IntPtr result;
        int hr = ((delegate* unmanaged[Stdcall]<IntPtr, Guid*, IntPtr*, int>)Vt(p)[0])(p, &iid, &result);
        return hr < 0 ? IntPtr.Zero : result;
    }

    private static bool EnsureDevice()
    {
        if (_winrtDevice != null) return true;
        if (_failed || !GraphicsCaptureSession.IsSupported()) return false;
        if (D3D11CreateDevice(IntPtr.Zero, 1, IntPtr.Zero, 0x20, IntPtr.Zero, 0, 7, out _device, out _, out _context) < 0)
        {
            _failed = true;
            return false;
        }
        var dxgi = Query(_device, IidDxgiDevice);
        if (dxgi == IntPtr.Zero || CreateDirect3D11DeviceFromDXGIDevice(dxgi, out var inspectable) < 0)
        {
            Release(dxgi);
            _failed = true;
            return false;
        }
        Release(dxgi);
        _winrtDevice = MarshalInterface<IDirect3DDevice>.FromAbi(inspectable);
        Release(inspectable);
        return true;
    }

    private static GraphicsCaptureItem? ItemFor(IntPtr hwnd)
    {
        using var factory = ActivationFactory.Get("Windows.Graphics.Capture.GraphicsCaptureItem");
        var interop = Query(factory.ThisPtr, IidItemInterop);
        if (interop == IntPtr.Zero) return null;
        try
        {
            IntPtr result;
            var iid = IidCaptureItem;
            int hr = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, Guid*, IntPtr*, int>)Vt(interop)[3])(interop, hwnd, &iid, &result);
            if (hr < 0) return null;
            var item = GraphicsCaptureItem.FromAbi(result);
            Release(result);
            return item;
        }
        finally
        {
            Release(interop);
        }
    }

    private static void Stop()
    {
        _session?.Dispose();
        _pool?.Dispose();
        _latest?.Dispose();
        _session = null;
        _pool = null;
        _latest = null;
        _item = null;
        _hwnd = IntPtr.Zero;
        FrameReady.Reset();
    }

    private static bool Start(IntPtr hwnd)
    {
        Stop();
        var item = ItemFor(hwnd);
        if (item == null) return false;
        if (!_accessAsked)
        {
            _accessAsked = true;
            try { _ = GraphicsCaptureAccess.RequestAccessAsync(GraphicsCaptureAccessKind.Borderless); } catch { }
        }
        _item = item;
        _hwnd = hwnd;
        _poolSize = item.Size;
        _pool = Direct3D11CaptureFramePool.CreateFreeThreaded(_winrtDevice!, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, _poolSize);
        _pool.FrameArrived += OnFrame;
        item.Closed += (_, _) => { lock (Gate) if (_item == item) Stop(); };
        _session = _pool.CreateCaptureSession(item);
        try { _session.IsCursorCaptureEnabled = false; } catch { }
        try { _session.IsBorderRequired = false; } catch { }
        _session.StartCapture();
        return true;
    }

    private static void OnFrame(Direct3D11CaptureFramePool pool, object _)
    {
        var frame = pool.TryGetNextFrame();
        if (frame == null) return;
        lock (Gate)
        {
            if (pool != _pool)
            {
                frame.Dispose();
                return;
            }
            if (DateTime.UtcNow - _lastUse > TimeSpan.FromSeconds(15))
            {
                frame.Dispose();
                Stop();
                return;
            }
            _latest?.Dispose();
            _latest = frame;
            if (frame.ContentSize.Width != _poolSize.Width || frame.ContentSize.Height != _poolSize.Height)
            {
                _poolSize = frame.ContentSize;
                pool.Recreate(_winrtDevice!, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, _poolSize);
            }
            FrameReady.Set();
        }
    }

    public static Bitmap? TryCapture(IntPtr hwnd, RECT area)
    {
        try
        {
            lock (Gate)
            {
                _lastUse = DateTime.UtcNow;
                if (!EnsureDevice()) return null;
                if (_hwnd != hwnd || _session == null)
                    if (!Start(hwnd)) return null;
            }
            if (!FrameReady.Wait(400)) return null;
            lock (Gate)
            {
                if (_latest == null || _hwnd != hwnd) return null;
                if (DwmGetWindowAttribute(hwnd, 9, out var bounds, Marshal.SizeOf<RECT>()) != 0) return null;
                return Copy(_latest, area, bounds);
            }
        }
        catch (Exception e)
        {
            Core.Log.Error("Захват окна", e);
            lock (Gate) Stop();
            return null;
        }
    }

    private static Bitmap? Copy(Direct3D11CaptureFrame frame, RECT area, RECT bounds)
    {
        int x = area.Left - bounds.Left, y = area.Top - bounds.Top;
        int w = Math.Max(1, area.Width), h = Math.Max(1, area.Height);
        var content = frame.ContentSize;
        if (x < 0 || y < 0 || x + w > content.Width || y + h > content.Height) return null;

        var surface = MarshalInterface<IDirect3DSurface>.FromManaged(frame.Surface);
        IntPtr access = IntPtr.Zero, texture = IntPtr.Zero, staging = IntPtr.Zero;
        try
        {
            access = Query(surface, IidDxgiAccess);
            if (access == IntPtr.Zero) return null;
            var iid = IidTexture2D;
            if (((delegate* unmanaged[Stdcall]<IntPtr, Guid*, IntPtr*, int>)Vt(access)[3])(access, &iid, &texture) < 0) return null;

            TextureDesc desc;
            ((delegate* unmanaged[Stdcall]<IntPtr, TextureDesc*, void>)Vt(texture)[10])(texture, &desc);
            var sd = new TextureDesc
            {
                Width = (uint)w, Height = (uint)h, MipLevels = 1, ArraySize = 1, Format = desc.Format,
                SampleCount = 1, Usage = 3, CpuAccess = 0x20000,
            };
            if (((delegate* unmanaged[Stdcall]<IntPtr, TextureDesc*, IntPtr, IntPtr*, int>)Vt(_device)[5])(_device, &sd, IntPtr.Zero, &staging) < 0) return null;

            var box = new Box { Left = (uint)x, Top = (uint)y, Front = 0, Right = (uint)(x + w), Bottom = (uint)(y + h), Back = 1 };
            ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, uint, uint, uint, IntPtr, uint, Box*, void>)Vt(_context)[46])(_context, staging, 0, 0, 0, 0, texture, 0, &box);

            Mapped mapped;
            if (((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, int, uint, Mapped*, int>)Vt(_context)[14])(_context, staging, 0, 1, 0, &mapped) < 0) return null;
            try
            {
                var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
                var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                for (int row = 0; row < h; row++)
                {
                    var src = (uint*)((byte*)mapped.Data + (long)row * mapped.RowPitch);
                    var dst = (uint*)((byte*)data.Scan0 + (long)row * data.Stride);
                    for (int col = 0; col < w; col++) dst[col] = src[col] | 0xFF000000;
                }
                bmp.UnlockBits(data);
                return bmp;
            }
            finally
            {
                ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, void>)Vt(_context)[15])(_context, staging, 0);
            }
        }
        finally
        {
            Release(staging);
            Release(texture);
            Release(access);
            Release(surface);
        }
    }
}
