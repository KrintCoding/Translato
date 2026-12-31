using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using Microsoft.UI.Dispatching;
using static Translato.Native.Win32;

namespace Translato.Native;

public sealed class StatusToast : NativeWindow
{
    private static readonly TimeSpan WorkingDelay = TimeSpan.FromMilliseconds(350);

    private readonly DispatcherQueueTimer _delay, _life;
    private RECT _area;
    private string _text = "";
    private bool _shown;

    public StatusToast(DispatcherQueue dq)
    {
        _delay = dq.CreateTimer();
        _delay.Interval = WorkingDelay;
        _delay.IsRepeating = false;
        _delay.Tick += (_, _) => Render();
        _life = dq.CreateTimer();
        _life.IsRepeating = false;
        _life.Tick += (_, _) => Hide();
        Create("Translato.StatusToast", WS_EX_LAYERED | WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TRANSPARENT,
            WS_POPUP, new RECT(0, 0, 1, 1));
        HideOverlayFromCapture(Handle);
    }

    public void Working(RECT area, string text)
    {
        _life.Stop();
        _area = area;
        _text = text;
        if (_shown) Render();
        else if (!_delay.IsRunning) _delay.Start();
    }

    public void Message(RECT area, string text, TimeSpan life)
    {
        _delay.Stop();
        _life.Stop();
        _area = area;
        _text = text;
        Render();
        _life.Interval = life;
        _life.Start();
    }

    public void Hide()
    {
        _delay.Stop();
        _life.Stop();
        if (!_shown) return;
        _shown = false;
        ShowWindow(Handle, SW_HIDE);
    }

    private void Render()
    {
        var monitor = MonitorOf(_area);
        using var bmp = Draw(_text, DpiOfMonitor(_area) / 96f, monitor.Width);
        var at = Place(_area, monitor, bmp.Size, DpiOfMonitor(_area) / 96f);
        Present(bmp, at.X, at.Y);
        _shown = true;
    }

    public static Bitmap Draw(string text, float scale, int maxWidth)
    {
        float padX = 14 * scale, padY = 9 * scale;
        using var font = new Font("Segoe UI", 14 * scale, FontStyle.Regular, GraphicsUnit.Pixel);
        using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        SizeF size;
        using (var probe = new Bitmap(1, 1))
        using (var g = Graphics.FromImage(probe))
            size = g.MeasureString(text, font, (int)(Math.Min(460 * scale, maxWidth - 40 * scale) - 2 * padX), format);
        var bmp = new Bitmap((int)Math.Ceiling(size.Width + 2 * padX) + 1, (int)Math.Ceiling(size.Height + 2 * padY) + 1, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            var box = new RectangleF(0.5f, 0.5f, bmp.Width - 1, bmp.Height - 1);
            using (var path = Rounded(box, 8 * scale))
            using (var back = new SolidBrush(Color.FromArgb(242, 32, 32, 32)))
            using (var border = new Pen(Color.FromArgb(70, 255, 255, 255), 1))
            {
                g.FillPath(back, path);
                g.DrawPath(border, path);
            }
            g.DrawString(text, font, Brushes.White, box, format);
        }
        return bmp;
    }

    public static Point Place(RECT area, RECT monitor, Size size, float scale)
    {
        int gap = (int)(10 * scale);
        int x = area.Left + (area.Width - size.Width) / 2;
        int y = area.Bottom + gap;
        if (y + size.Height + gap > monitor.Bottom) y = area.Top - gap - size.Height;
        if (y < monitor.Top + gap) y = Math.Min(area.Bottom, monitor.Bottom) - size.Height - (int)(56 * scale);
        return new Point(
            Math.Clamp(x, monitor.Left, Math.Max(monitor.Left, monitor.Right - size.Width)),
            Math.Clamp(y, monitor.Top, Math.Max(monitor.Top, monitor.Bottom - size.Height)));
    }

    private void Present(Bitmap bmp, int x, int y)
    {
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

    public override void Dispose()
    {
        _delay.Stop();
        _life.Stop();
        base.Dispose();
    }
}
