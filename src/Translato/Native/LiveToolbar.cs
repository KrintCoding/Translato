using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using static Translato.Native.Win32;

namespace Translato.Native;

public sealed class LiveToolbar : NativeWindow
{
    public enum Button { Move, Pause, Original, Panel, Close }

    private static readonly Button[] Order = [Button.Move, Button.Pause, Button.Original, Button.Panel, Button.Close];

    public event Action<Button>? Clicked;
    public event Action<int, int>? Moving;
    public event Action<int, int>? Moved;

    public bool IsDragging { get; private set; }
    private POINT _dragStart, _lastDrag;

    public bool IsShown { get; private set; }
    public RECT Bounds { get; private set; }

    public bool Paused { get; set; }
    public bool ShowingOriginal { get; set; }
    public bool PanelMode { get; set; }

    private int _hover = -1;
    private float _scale = 1;
    private int _x, _y;

    private static string? _iconFont;

    private static string IconFont
    {
        get
        {
            if (_iconFont != null) return _iconFont;
            using var fonts = new InstalledFontCollection();
            return _iconFont = fonts.Families.Any(f => f.Name == "Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";
        }
    }

    public LiveToolbar()
    {
        Create("Translato.LiveToolbar", WS_EX_LAYERED | WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE,
            WS_POPUP, new RECT(0, 0, 1, 1));
        HideOverlayFromCapture(Handle);
    }

    private float Btn => 34 * _scale;
    private float Pad => 4 * _scale;
    private float CaptionH => 26 * _scale;
    private int PillW => (int)Math.Ceiling(Order.Length * Btn + 2 * Pad);
    private int PillH => (int)Math.Ceiling(Btn + 2 * Pad);

    public static (int W, int H) SizeFor(float scale) =>
        ((int)Math.Ceiling(Order.Length * 34 * scale + 8 * scale), (int)Math.Ceiling(34 * scale + 8 * scale));

    public void ShowAt(int x, int y, float scale)
    {
        _x = x;
        _y = y;
        _scale = scale;
        Render();
        IsShown = true;
    }

    public void Hide()
    {
        if (!IsShown) return;
        ShowWindow(Handle, SW_HIDE);
        IsShown = false;
        _hover = -1;
    }

    public void UpdateHover(POINT pt)
    {
        if (!IsShown) return;
        int idx = HitTest(pt.X - _x, pt.Y - _y);
        if (idx == _hover) return;
        _hover = idx;
        CursorId = idx >= 0 && Order[idx] == Button.Move ? 32646 : IDC_ARROW;
        Render();
    }

    public void Refresh()
    {
        if (IsShown) Render();
    }

    private int HitTest(int x, int y)
    {
        if (y < Pad || y > Pad + Btn || x < Pad) return -1;
        int i = (int)((x - Pad) / Btn);
        return i >= 0 && i < Order.Length ? i : -1;
    }

    private (string Glyph, string Caption, bool Active) Look(Button b) => b switch
    {
        Button.Move => ("", Core.Loc.T("live.move"), false),
        Button.Pause => Paused ? ("", Core.Loc.T("live.resume"), true) : ("", Core.Loc.T("live.pause"), false),
        Button.Original => ("", Core.Loc.T(ShowingOriginal ? "live.showTranslation" : "live.showOriginal"), ShowingOriginal),
        Button.Panel => ("", Core.Loc.T(PanelMode ? "live.overText" : "live.asPanel"), PanelMode),
        _ => ("", Core.Loc.T("live.close"), false),
    };

    private void Render()
    {
        int w = PillW, h = PillH;
        string? caption = _hover >= 0 ? Look(Order[_hover]).Caption : null;
        using var captionFont = new Font("Segoe UI", 12 * _scale, FontStyle.Regular, GraphicsUnit.Pixel);
        int totalW = w, totalH = h;
        float captionW = 0;
        if (caption != null)
        {
            using var probe = new Bitmap(1, 1);
            using var pg = Graphics.FromImage(probe);
            captionW = pg.MeasureString(caption, captionFont).Width + 16 * _scale;
            totalW = Math.Max(w, (int)Math.Ceiling(captionW));
            totalH = h + (int)Math.Ceiling(CaptionH + 4 * _scale);
        }

        using var bmp = new Bitmap(totalW, totalH, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            float ox = totalW - w;

            using (var path = Rounded(new RectangleF(ox + 0.5f, 0.5f, w - 1, h - 1), 8 * _scale))
            using (var bg = new SolidBrush(Color.FromArgb(242, 32, 32, 32)))
            using (var border = new Pen(Color.FromArgb(70, 255, 255, 255), 1))
            {
                g.FillPath(bg, path);
                g.DrawPath(border, path);
            }

            using var iconFont = new Font(IconFont, 14 * _scale, FontStyle.Regular, GraphicsUnit.Pixel);
            using var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            for (int i = 0; i < Order.Length; i++)
            {
                var (glyph, _, active) = Look(Order[i]);
                var cell = new RectangleF(ox + Pad + i * Btn, Pad, Btn, Btn);
                var inner = RectangleF.Inflate(cell, -2 * _scale, -2 * _scale);
                if (i == _hover || active)
                {
                    var fill = Order[i] == Button.Close && i == _hover ? Color.FromArgb(255, 196, 43, 28)
                        : i == _hover ? Color.FromArgb(60, 255, 255, 255) : Color.FromArgb(35, 255, 255, 255);
                    using var hb = new SolidBrush(fill);
                    using var hp = Rounded(inner, 5 * _scale);
                    g.FillPath(hb, hp);
                }
                if (Order[i] == Button.Move) DrawGrip(g, cell);
                else g.DrawString(glyph, iconFont, Brushes.White, cell, fmt);
            }

            if (caption != null)
            {
                var box = new RectangleF(totalW - captionW, h + 4 * _scale, captionW, CaptionH);
                using (var cp = Rounded(box, 5 * _scale))
                using (var cb = new SolidBrush(Color.FromArgb(242, 32, 32, 32)))
                    g.FillPath(cb, cp);
                g.DrawString(caption, captionFont, Brushes.White, box, fmt);
            }
        }

        int left = _x - (totalW - w);
        Present(bmp, left, _y);
        Bounds = new RECT(_x, _y, _x + w, _y + h);
        _originX = left;
    }

    private int _originX;

    private void Present(Bitmap bmp, int x, int y)
    {
        if (Environment.GetEnvironmentVariable("TRANSLATO_DUMP_OVERLAY") is { Length: > 0 } dumpDir)
        {
            try
            {
                bmp.Save(Path.Combine(dumpDir, $"toolbar-{DateTime.Now:HHmmss-fff}.png"));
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

    private void DrawGrip(Graphics g, RectangleF cell)
    {
        float d = 2.6f * _scale, gap = 5 * _scale;
        float cx = cell.Left + cell.Width / 2, cy = cell.Top + cell.Height / 2;
        for (int col = 0; col < 2; col++)
            for (int row = -1; row <= 1; row++)
                g.FillEllipse(Brushes.White, cx + (col - 0.5f) * gap - d / 2, cy + row * gap - d / 2, d, d);
    }

    private static GraphicsPath Rounded(RectangleF r, float radius)
    {
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        var p = new GraphicsPath();
        p.AddArc(r.Left, r.Top, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    protected override IntPtr WndProc(uint msg, IntPtr w, IntPtr l)
    {
        switch (msg)
        {
            case WM_MOUSEACTIVATE:
                return new IntPtr(MA_NOACTIVATE);
            case WM_LBUTTONDOWN:
            {
                var pt = PointFromLParam(l);
                if (HitTest(pt.X - (_x - _originX), pt.Y) is int i && i >= 0 && Order[i] == Button.Move)
                {
                    IsDragging = true;
                    GetCursorPos(out _dragStart);
                    SetCapture(Handle);
                }
                return IntPtr.Zero;
            }
            case WM_MOUSEMOVE:
                if (IsDragging)
                {
                    GetCursorPos(out var now);
                    if (now.X == _lastDrag.X && now.Y == _lastDrag.Y) return IntPtr.Zero;
                    _lastDrag = now;
                    Moving?.Invoke(now.X - _dragStart.X, now.Y - _dragStart.Y);
                }
                return IntPtr.Zero;
            case WM_CAPTURECHANGED:
                if (IsDragging)
                {
                    IsDragging = false;
                    GetCursorPos(out var end);
                    Moved?.Invoke(end.X - _dragStart.X, end.Y - _dragStart.Y);
                }
                return IntPtr.Zero;
            case WM_LBUTTONUP:
            {
                if (IsDragging)
                {
                    ReleaseCapture();
                    return IntPtr.Zero;
                }
                var pt = PointFromLParam(l);
                int idx = HitTest(pt.X - (_x - _originX), pt.Y);
                if (idx >= 0) Clicked?.Invoke(Order[idx]);
                return IntPtr.Zero;
            }
        }
        return base.WndProc(msg, w, l);
    }
}
