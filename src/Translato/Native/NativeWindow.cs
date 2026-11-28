using System.Runtime.InteropServices;
using static Translato.Native.Win32;

namespace Translato.Native;

public abstract class NativeWindow : IDisposable
{
    private static readonly Dictionary<IntPtr, NativeWindow> Windows = new();
    private static readonly HashSet<string> Classes = new();
    private static readonly WndProc Proc = StaticWndProc;
    [ThreadStatic] private static NativeWindow? _creating;

    public IntPtr Handle { get; private set; }
    protected int CursorId { get; set; } = IDC_ARROW;

    protected void Create(string className, uint exStyle, uint style, RECT r, string? title = null)
    {
        if (Classes.Add(className))
        {
            var wc = new WNDCLASSEX
            {
                cbSize = (uint)Marshal.SizeOf<WNDCLASSEX>(),
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(Proc),
                hInstance = GetModuleHandleW(null),
                lpszClassName = className,
            };
            if (RegisterClassExW(ref wc) == 0)
                throw new InvalidOperationException($"RegisterClassEx({className}) failed: {Marshal.GetLastWin32Error()}");
        }
        _creating = this;
        try
        {
            Handle = CreateWindowExW(exStyle, className, title, style, r.Left, r.Top, r.Width, r.Height,
                IntPtr.Zero, IntPtr.Zero, GetModuleHandleW(null), IntPtr.Zero);
        }
        finally
        {
            _creating = null;
        }
        if (Handle == IntPtr.Zero)
            throw new InvalidOperationException($"CreateWindowEx({className}) failed: {Marshal.GetLastWin32Error()}");
    }

    private static IntPtr StaticWndProc(IntPtr hwnd, uint msg, IntPtr w, IntPtr l)
    {
        if (!Windows.TryGetValue(hwnd, out var win))
        {
            if (_creating == null) return DefWindowProcW(hwnd, msg, w, l);
            win = _creating;
            win.Handle = hwnd;
            Windows[hwnd] = win;
        }
        try
        {
            if (msg == WM_SETCURSOR)
            {
                SetCursor(LoadCursorW(IntPtr.Zero, new IntPtr(win.CursorId)));
                return new IntPtr(1);
            }
            var result = win.WndProc(msg, w, l);
            if (msg == WM_NCDESTROY)
            {
                Windows.Remove(hwnd);
                win.Handle = IntPtr.Zero;
            }
            return result;
        }
        catch (Exception e)
        {
            Core.Log.Error("WndProc", e);
            return DefWindowProcW(hwnd, msg, w, l);
        }
    }

    protected virtual IntPtr WndProc(uint msg, IntPtr w, IntPtr l) => DefWindowProcW(Handle, msg, w, l);

    protected static POINT PointFromLParam(IntPtr l)
    {
        long v = l.ToInt64();
        return new POINT { X = (short)(v & 0xFFFF), Y = (short)((v >> 16) & 0xFFFF) };
    }

    public virtual void Dispose()
    {
        if (Handle != IntPtr.Zero) DestroyWindow(Handle);
        GC.SuppressFinalize(this);
    }
}
