using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using static Translato.Native.Win32;

namespace Translato.Native;

public sealed class LiveFrame : NativeWindow
{
    [Flags]
    private enum Edge { None = 0, Left = 1, Top = 2, Right = 4, Bottom = 8, Move = 16 }

    private const int IDC_SIZENWSE = 32642, IDC_SIZENESW = 32643, IDC_SIZEWE = 32644, IDC_SIZENS = 32645;

    public event Action<RECT>? Resizing;
    public event Action<RECT>? Resized;

    public bool IsShown { get; private set; }
    public bool IsDragging => _drag != Edge.None;

    private RECT _area;
    private float _scale = 1;
    private bool _hover, _always;
    private Color _accent;
    private Edge _drag;
    private POINT _dragStart;
    private RECT _dragFrom;

    public LiveFrame()
    {
        Create("Translato.LiveFrame", WS_EX_LAYERED | WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TRANSPARENT,
            WS_POPUP, new RECT(0, 0, 1, 1));
        HideOverlayFromCapture(Handle);
    }

    private int Grip => (int)Math.Ceiling(7 * _scale);

    private int Margin => Grip + 2;

    public RECT HitZone => new(_area.Left - Margin, _area.Top - Margin, _area.Right + Margin, _area.Bottom + Margin);

    public void Update(RECT area, float scale, bool hover, bool always, uint accentBgr)
    {
        _area = area;
        _scale = scale;
        _hover = hover || IsDragging;
        _always = always;
        _accent = Color.FromArgb(255, (int)(accentBgr & 0xFF), (int)((accentBgr >> 8) & 0xFF), (int)((accentBgr >> 16) & 0xFF));
        Render();
    }

    public void Hide()
    {
        if (!IsShown) return;
        ShowWindow(Handle, SW_HIDE);
        IsShown = false;
    }

    private void Render()
    {
        if (!_hover && !_always)
        {
            Hide();
            return;
        }
        if (_hover) RemoveExStyle(Handle, WS_EX_TRANSPARENT);
        else AddExStyle(Handle, WS_EX_TRANSPARENT);

        int m = Margin;
        int w = _area.Width + 2 * m, h = _area.Height + 2 * m;
        using var bmp = new Bitmap(Math.Max(1, w), Math.Max(1, h), PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var line = new RectangleF(m - 0.5f, m - 0.5f, _area.Width + 1, _area.Height + 1);
            if (_hover)
            {
                using (var grab = new Pen(Color.FromArgb(1, 0, 0, 0), Grip * 2))
                    g.DrawRectangle(grab, line.X, line.Y, line.Width, line.Height);
                using (var pen = new Pen(_accent, Math.Max(2, 2 * _scale)))
                    g.DrawRectangle(pen, line.X, line.Y, line.Width, line.Height);
                float s = 8 * _scale;
                using var fill = new SolidBrush(Color.White);
                using var edge = new Pen(_accent, Math.Max(1.5f, 1.5f * _scale));
                foreach (var (x, y) in HandlePoints(line))
                {
                    var r = new RectangleF(x - s / 2, y - s / 2, s, s);
                    g.FillRectangle(fill, r);
                    g.DrawRectangle(edge, r.X, r.Y, r.Width, r.Height);
                }
            }
            else
            {
                using var pen = new Pen(Color.FromArgb(190, _accent), Math.Max(1, 1.25f * _scale));
                g.DrawRectangle(pen, line.X, line.Y, line.Width, line.Height);
            }
        }
        Present(bmp, _area.Left - m, _area.Top - m);
        IsShown = true;
    }

    private static IEnumerable<(float X, float Y)> HandlePoints(RectangleF r)
    {
        float cx = r.Left + r.Width / 2, cy = r.Top + r.Height / 2;
        yield return (r.Left, r.Top);
        yield return (cx, r.Top);
        yield return (r.Right, r.Top);
        yield return (r.Right, cy);
        yield return (r.Right, r.Bottom);
        yield return (cx, r.Bottom);
        yield return (r.Left, r.Bottom);
        yield return (r.Left, cy);
    }

    private void Present(Bitmap bmp, int x, int y)
    {
        if (Environment.GetEnvironmentVariable("TRANSLATO_DUMP_OVERLAY") is { Length: > 0 } dumpDir)
        {
            try
            {
                bmp.Save(Path.Combine(dumpDir, $"frame-{(_hover ? "hover" : "idle")}-{DateTime.Now:HHmmss-fff}.png"));
            }
            catch
            {
            }
        }
        IntPtr hBitmap = bmp.GetHbitmap(Color.FromArgb(0));
        IntPtr screenDc = GetDC(IntPtr.Zero);
        IntPtr memDc = CreateCompatibleDC(screenDc);
        IntPtr old = SelectObject(memDc, hBitmap);
        try
        {
            var size = new SIZE { CX = bmp.Width, CY = bmp.Height };
            var src = new POINT();
            var dst = new POINT { X = x, Y = y };
            var blend = new BLENDFUNCTION { BlendOp = AC_SRC_OVER, SourceConstantAlpha = 255, AlphaFormat = AC_SRC_ALPHA };
            UpdateLayeredWindow(Handle, screenDc, ref dst, ref size, memDc, ref src, 0, ref blend, ULW_ALPHA);
        }
        finally
        {
            SelectObject(memDc, old);
            DeleteObject(hBitmap);
            DeleteDC(memDc);
            ReleaseDC(IntPtr.Zero, screenDc);
        }
        SetWindowPos(Handle, HWND_TOPMOST, x, y, bmp.Width, bmp.Height, SWP_NOACTIVATE | SWP_SHOWWINDOW);
    }

    private Edge EdgeAt(POINT p)
    {
        int m = Margin, g = Grip + 2;
        int x = p.X - m, y = p.Y - m;
        int corner = (int)(10 * _scale);
        var e = Edge.None;
        if (Math.Abs(x) <= g || (x < corner && Math.Abs(y) <= g) || (x < corner && Math.Abs(y - _area.Height) <= g)) e |= Edge.Left;
        if (Math.Abs(x - _area.Width) <= g || (x > _area.Width - corner && (Math.Abs(y) <= g || Math.Abs(y - _area.Height) <= g))) e |= Edge.Right;
        if (Math.Abs(y) <= g || (y < corner && (Math.Abs(x) <= g || Math.Abs(x - _area.Width) <= g))) e |= Edge.Top;
        if (Math.Abs(y - _area.Height) <= g || (y > _area.Height - corner && (Math.Abs(x) <= g || Math.Abs(x - _area.Width) <= g))) e |= Edge.Bottom;
        if ((e & Edge.Left) != 0 && (e & Edge.Right) != 0) e &= ~Edge.Right;
        if ((e & Edge.Top) != 0 && (e & Edge.Bottom) != 0) e &= ~Edge.Bottom;
        return e;
    }

    private static int CursorFor(Edge e) => e switch
    {
        Edge.Left | Edge.Top or Edge.Right | Edge.Bottom => IDC_SIZENWSE,
        Edge.Right | Edge.Top or Edge.Left | Edge.Bottom => IDC_SIZENESW,
        Edge.Left or Edge.Right => IDC_SIZEWE,
        Edge.Top or Edge.Bottom => IDC_SIZENS,
        _ => IDC_ARROW,
    };

    private RECT DraggedRect(POINT screen)
    {
        int dx = screen.X - _dragStart.X, dy = screen.Y - _dragStart.Y;
        int min = (int)(40 * _scale);
        var r = _dragFrom;
        int l = r.Left, t = r.Top, rr = r.Right, b = r.Bottom;
        if ((_drag & Edge.Left) != 0) l = Math.Min(r.Left + dx, r.Right - min);
        if ((_drag & Edge.Right) != 0) rr = Math.Max(r.Right + dx, r.Left + min);
        if ((_drag & Edge.Top) != 0) t = Math.Min(r.Top + dy, r.Bottom - min / 2);
        if ((_drag & Edge.Bottom) != 0) b = Math.Max(r.Bottom + dy, r.Top + min / 2);
        return new RECT(l, t, rr, b);
    }

    protected override IntPtr WndProc(uint msg, IntPtr w, IntPtr l)
    {
        switch (msg)
        {
            case WM_MOUSEACTIVATE:
                return new IntPtr(MA_NOACTIVATE);
            case WM_MOUSEMOVE:
                if (_drag != Edge.None)
                {
                    GetCursorPos(out var now);
                    var r = DraggedRect(now);
                    if (r.Left == _area.Left && r.Top == _area.Top && r.Right == _area.Right && r.Bottom == _area.Bottom)
                        return IntPtr.Zero;
                    _area = r;
                    Render();
                    Resizing?.Invoke(r);
                }
                else CursorId = CursorFor(EdgeAt(PointFromLParam(l)));
                return IntPtr.Zero;
            case WM_LBUTTONDOWN:
            {
                var e = EdgeAt(PointFromLParam(l));
                if (e == Edge.None) return IntPtr.Zero;
                _drag = e;
                GetCursorPos(out _dragStart);
                _dragFrom = _area;
                CursorId = CursorFor(e);
                SetCapture(Handle);
                return IntPtr.Zero;
            }
            case WM_LBUTTONUP:
                if (_drag != Edge.None)
                {
                    GetCursorPos(out var end);
                    var r = DraggedRect(end);
                    _drag = Edge.None;
                    ReleaseCapture();
                    _area = r;
                    Resized?.Invoke(r);
                }
                return IntPtr.Zero;
            case WM_CAPTURECHANGED:
                if (_drag != Edge.None)
                {
                    _drag = Edge.None;
                    Resized?.Invoke(_area);
                }
                return IntPtr.Zero;
        }
        return base.WndProc(msg, w, l);
    }
}
