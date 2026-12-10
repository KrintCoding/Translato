using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using static Translato.Native.Win32;

namespace Translato.Native;

public sealed class SelectionWindow : NativeWindow
{
    private readonly RECT _bounds;
    private readonly Bitmap _shot;
    private readonly IntPtr _brightDc, _brightBmp, _brightOld;
    private readonly IntPtr _dimDc, _dimBmp, _dimOld;
    private readonly Color _accent;
    private readonly Action<RECT?, Bitmap?> _done;
    private readonly IntPtr _prevForeground;
    private readonly float _scale;
    private readonly Hint _hint;
    private POINT _start;
    private RECT _sel;
    private bool _dragging, _finished;

    public static bool IsActive { get; private set; }

    public static void Pick(uint accent, Action<RECT?, Bitmap?> done)
    {
        if (IsActive) return;
        IsActive = true;
        try
        {
            _ = new SelectionWindow(accent, done);
        }
        catch (Exception e)
        {
            Core.Log.Error("Выделение", e);
            IsActive = false;
            done(null, null);
        }
    }

    private const int EscHotkeyId = 0x7E5C;

    private SelectionWindow(uint accent, Action<RECT?, Bitmap?> done)
    {
        _done = done;
        _prevForeground = GetForegroundWindow();
        _bounds = MonitorUnderCursor();
        _scale = DpiOfMonitor(_bounds) / 96f;
        _accent = Color.FromArgb(255, (int)(accent & 0xFF), (int)((accent >> 8) & 0xFF), (int)((accent >> 16) & 0xFF));
        _hint = new Hint(_scale);

        try
        {
            _shot = Capture(_bounds);
            using (var dim = new Bitmap(_shot))
            {
                using (var g = Graphics.FromImage(dim))
                using (var veil = new SolidBrush(Color.FromArgb(120, 0, 0, 0)))
                    g.FillRectangle(veil, 0, 0, dim.Width, dim.Height);
                (_dimDc, _dimBmp, _dimOld) = ToMemoryDc(dim);
            }
            (_brightDc, _brightBmp, _brightOld) = ToMemoryDc(_shot);

            CursorId = IDC_CROSS;
            Create("Translato.Selection", WS_EX_TOPMOST | WS_EX_TOOLWINDOW, WS_POPUP, _bounds);
        }
        catch
        {
            ReleaseResources();
            throw;
        }
        HideOverlayFromCapture(Handle);
        var cancel = Core.SettingsStore.Current.CancelHotkey;
        if (cancel.Kind == "key") RegisterHotKey(Handle, EscHotkeyId, cancel.Mods | 0x4000, cancel.Vk);
        ShowWindow(Handle, SW_SHOW);
        UpdateWindow(Handle);
        SetForegroundWindow(Handle);
    }

    private void ReleaseResources()
    {
        if (_brightDc != IntPtr.Zero)
        {
            SelectObject(_brightDc, _brightOld);
            DeleteDC(_brightDc);
        }
        if (_dimDc != IntPtr.Zero)
        {
            SelectObject(_dimDc, _dimOld);
            DeleteDC(_dimDc);
        }
        if (_brightBmp != IntPtr.Zero) DeleteObject(_brightBmp);
        if (_dimBmp != IntPtr.Zero) DeleteObject(_dimBmp);
        _shot?.Dispose();
        _hint.Dispose();
    }

    private static Bitmap Capture(RECT r)
    {
        var bmp = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        IntPtr dst = g.GetHdc();
        IntPtr screen = GetDC(IntPtr.Zero);
        try
        {
            BitBlt(dst, 0, 0, r.Width, r.Height, screen, r.Left, r.Top, 0x00CC0020 | 0x40000000);
        }
        finally
        {
            ReleaseDC(IntPtr.Zero, screen);
            g.ReleaseHdc(dst);
        }
        return bmp;
    }

    private static (IntPtr dc, IntPtr bmp, IntPtr old) ToMemoryDc(Bitmap source)
    {
        IntPtr screen = GetDC(IntPtr.Zero);
        IntPtr dc = CreateCompatibleDC(screen);
        ReleaseDC(IntPtr.Zero, screen);
        IntPtr hbmp = source.GetHbitmap();
        return (dc, hbmp, SelectObject(dc, hbmp));
    }

    private void Finish(RECT? result)
    {
        if (_finished) return;
        _finished = true;
        ReleaseCapture();

        Bitmap? crop = null;
        RECT? screenRect = null;
        if (result is { } r)
        {
            crop = _shot.Clone(new Rectangle(r.Left, r.Top, r.Width, r.Height), PixelFormat.Format32bppArgb);
            screenRect = new RECT(r.Left + _bounds.Left, r.Top + _bounds.Top, r.Right + _bounds.Left, r.Bottom + _bounds.Top);
        }

        UnregisterHotKey(Handle, EscHotkeyId);
        Dispose();
        ReleaseResources();
        IsActive = false;
        if (_prevForeground != IntPtr.Zero && IsWindow(_prevForeground)) SetForegroundWindow(_prevForeground);
        _done(screenRect, crop);
    }

    private RECT Normalize(POINT a, POINT b)
    {
        int w = _bounds.Width, h = _bounds.Height;
        return new RECT(
            Math.Clamp(Math.Min(a.X, b.X), 0, w), Math.Clamp(Math.Min(a.Y, b.Y), 0, h),
            Math.Clamp(Math.Max(a.X, b.X), 0, w), Math.Clamp(Math.Max(a.Y, b.Y), 0, h));
    }

    private void Invalidate(RECT r)
    {
        int pad = (int)(60 * _scale);
        var inflated = new RECT(r.Left - pad, r.Top - pad, r.Right + pad, r.Bottom + pad);
        InvalidateRect(Handle, ref inflated, false);
    }

    private RectangleF HintRect()
    {
        float w = MathF.Ceiling(_hint.Width), h = _hint.Height;
        return new RectangleF(MathF.Round((_bounds.Width - w) / 2), 36 * _scale, w, h);
    }

    protected override IntPtr WndProc(uint msg, IntPtr w, IntPtr l)
    {
        switch (msg)
        {
            case WM_ERASEBKGND:
                return new IntPtr(1);
            case WM_PAINT:
                Paint();
                return IntPtr.Zero;
            case WM_LBUTTONDOWN:
                _start = PointFromLParam(l);
                _sel = Normalize(_start, _start);
                _dragging = true;
                SetCapture(Handle);
                var hint = HintRect();
                var hr = new RECT((int)hint.Left - 4, (int)hint.Top - 4, (int)hint.Right + 4, (int)hint.Bottom + 4);
                InvalidateRect(Handle, ref hr, false);
                return IntPtr.Zero;
            case WM_MOUSEMOVE:
                if (_dragging)
                {
                    var old = _sel;
                    _sel = Normalize(_start, PointFromLParam(l));
                    Invalidate(Union(old, _sel));
                }
                return IntPtr.Zero;
            case WM_LBUTTONUP:
                if (_dragging)
                {
                    _dragging = false;
                    var r = Normalize(_start, PointFromLParam(l));
                    Finish(r.Width < 12 || r.Height < 8 ? null : r);
                }
                return IntPtr.Zero;
            case WM_RBUTTONDOWN:
                Finish(null);
                return IntPtr.Zero;
            case WM_KEYDOWN:
                if (Core.SettingsStore.Current.CancelHotkey is { Kind: "key", Mods: 0 } k && (int)w == k.Vk) Finish(null);
                return IntPtr.Zero;
            case WM_MBUTTONDOWN:
            case WM_XBUTTONDOWN:
            {
                var b = Core.SettingsStore.Current.CancelHotkey;
                string pressed = msg == WM_MBUTTONDOWN ? "middle" : ((w.ToInt64() >> 16) & 0xFFFF) == 1 ? "x1" : "x2";
                if (b.Kind == "mouse" && b.Button == pressed) Finish(null);
                return IntPtr.Zero;
            }
            case WM_HOTKEY:
                if ((int)w == EscHotkeyId) Finish(null);
                return IntPtr.Zero;
            case WM_CAPTURECHANGED:
                return IntPtr.Zero;
        }
        return base.WndProc(msg, w, l);
    }

    private static RECT Union(RECT a, RECT b) => new(
        Math.Min(a.Left, b.Left), Math.Min(a.Top, b.Top), Math.Max(a.Right, b.Right), Math.Max(a.Bottom, b.Bottom));

    private void Paint()
    {
        var hdc = BeginPaint(Handle, out var ps);
        var rc = ps.rcPaint;
        int pw = Math.Max(1, rc.Width), ph = Math.Max(1, rc.Height);

        IntPtr back = CreateCompatibleDC(hdc);
        IntPtr backBmp = CreateCompatibleBitmap(hdc, pw, ph);
        IntPtr old = SelectObject(back, backBmp);
        try
        {
            BitBlt(back, 0, 0, pw, ph, _dimDc, rc.Left, rc.Top, 0x00CC0020);
            bool hasSel = _dragging && _sel.Width > 0 && _sel.Height > 0;
            if (hasSel)
            {
                int x0 = Math.Max(_sel.Left, rc.Left), y0 = Math.Max(_sel.Top, rc.Top);
                int x1 = Math.Min(_sel.Right, rc.Right), y1 = Math.Min(_sel.Bottom, rc.Bottom);
                if (x1 > x0 && y1 > y0)
                    BitBlt(back, x0 - rc.Left, y0 - rc.Top, x1 - x0, y1 - y0, _brightDc, x0, y0, 0x00CC0020);
            }

            using (var g = Graphics.FromHdc(back))
            {
                g.TranslateTransform(-rc.Left, -rc.Top);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                if (hasSel) DrawSelectionChrome(g);
                else if (!_dragging) DrawHint(g);
            }

            BitBlt(hdc, rc.Left, rc.Top, pw, ph, back, 0, 0, 0x00CC0020);
        }
        finally
        {
            SelectObject(back, old);
            DeleteObject(backBmp);
            DeleteDC(back);
            EndPaint(Handle, ref ps);
        }
    }

    private void DrawSelectionChrome(Graphics g)
    {
        var accent = _accent;
        float t = Math.Max(2, 2 * _scale);
        using (var pen = new Pen(accent, t) { Alignment = PenAlignment.Inset })
            g.DrawRectangle(pen, _sel.Left - t, _sel.Top - t, _sel.Width + 2 * t - 1, _sel.Height + 2 * t - 1);

        var text = $"{_sel.Width} × {_sel.Height}";
        using var font = new Font("Segoe UI", 12 * _scale, FontStyle.Regular, GraphicsUnit.Pixel);
        var size = g.MeasureString(text, font);
        float px = 8 * _scale, py = 3 * _scale;
        float bx = _sel.Left, by = _sel.Bottom + 8 * _scale;
        if (by + size.Height + 2 * py > _bounds.Height) by = _sel.Top - size.Height - 2 * py - 8 * _scale;
        if (by < 0) by = _sel.Top + 8 * _scale;
        var box = new RectangleF(bx, by, size.Width + 2 * px, size.Height + 2 * py);
        using (var path = Rounded(box, 4 * _scale))
        using (var bg = new SolidBrush(Color.FromArgb(235, 32, 32, 32)))
            g.FillPath(bg, path);
        g.DrawString(text, font, Brushes.White, box.Left + px, box.Top + py);
    }

    private sealed class Hint : IDisposable
    {
        public readonly Font Title, Body, Key;
        public readonly StringFormat Fmt = (StringFormat)StringFormat.GenericTypographic.Clone();
        public readonly string TitleText, Before, KeyText, After;
        public readonly float Pad, Gap, KeyPad, Space, Height, TitleW, BeforeW, KeyW, AfterW, Width;

        public Hint(float s)
        {
            Fmt.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
            Title = new Font("Segoe UI Semibold", 14 * s, FontStyle.Regular, GraphicsUnit.Pixel);
            Body = new Font("Segoe UI", 13 * s, FontStyle.Regular, GraphicsUnit.Pixel);
            Key = new Font("Segoe UI Semibold", 12 * s, FontStyle.Regular, GraphicsUnit.Pixel);
            TitleText = Core.Loc.T("sel.hint.title");
            KeyText = InputHook.Describe(Core.SettingsStore.Current.CancelHotkey, shortName: true);
            var cancel = Core.Loc.T("sel.hint.cancel");
            int i = cancel.IndexOf("{0}", StringComparison.Ordinal);
            Before = i < 0 ? "" : cancel[..i].Trim();
            After = i < 0 ? cancel.Trim() : cancel[(i + 3)..].Trim();
            Pad = 18 * s; Gap = 14 * s; KeyPad = 7 * s; Space = 6 * s; Height = 40 * s;
            using var probe = new Bitmap(1, 1);
            using var g = Graphics.FromImage(probe);
            float W(string t, Font f) => t.Length == 0 ? 0 : g.MeasureString(t, f, PointF.Empty, Fmt).Width;
            TitleW = W(TitleText, Title);
            BeforeW = Before.Length == 0 ? 0 : W(Before, Body) + Space;
            KeyW = W(KeyText, Key) + 2 * KeyPad;
            AfterW = After.Length == 0 ? 0 : W(After, Body) + Space;
            Width = Pad + TitleW + 2 * Gap + 1 + BeforeW + KeyW + AfterW + Pad;
        }

        public void Dispose()
        {
            Title.Dispose();
            Body.Dispose();
            Key.Dispose();
            Fmt.Dispose();
        }
    }

    private void DrawHint(Graphics g)
    {
        var h = _hint;
        var r = HintRect();
        using (var path = Rounded(r, r.Height / 2))
        using (var bg = new SolidBrush(Color.FromArgb(242, 28, 28, 30)))
        using (var border = new Pen(Color.FromArgb(50, 255, 255, 255), 1))
        {
            g.FillPath(bg, path);
            g.DrawPath(border, path);
        }
        float cy = r.Top + r.Height / 2;
        void Text(string t, Font f, Brush b, float x)
        {
            if (t.Length == 0) return;
            g.DrawString(t, f, b, x, cy - f.GetHeight(g) / 2, h.Fmt);
        }
        using var dim = new SolidBrush(Color.FromArgb(185, 255, 255, 255));
        float x = r.Left + h.Pad;
        Text(h.TitleText, h.Title, Brushes.White, x);
        x += h.TitleW + h.Gap;
        using (var sep = new Pen(Color.FromArgb(60, 255, 255, 255), 1))
            g.DrawLine(sep, x, r.Top + r.Height * 0.28f, x, r.Bottom - r.Height * 0.28f);
        x += 1 + h.Gap;
        Text(h.Before, h.Body, dim, x);
        x += h.BeforeW;
        float kh = 22 * _scale;
        var key = new RectangleF(x, cy - kh / 2, h.KeyW, kh);
        using (var kp = Rounded(key, 5 * _scale))
        using (var kb = new SolidBrush(Color.FromArgb(255, 58, 58, 62)))
        using (var ko = new Pen(Color.FromArgb(90, 255, 255, 255), 1))
        {
            g.FillPath(kb, kp);
            g.DrawPath(ko, kp);
        }
        Text(h.KeyText, h.Key, Brushes.White, x + h.KeyPad);
        x += h.KeyW;
        Text(h.After, h.Body, dim, x + h.Space);
    }

    private static GraphicsPath Rounded(RectangleF r, float radius)
    {
        float d = radius * 2;
        var p = new GraphicsPath();
        p.AddArc(r.Left, r.Top, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool UpdateWindow(IntPtr hwnd);
}
