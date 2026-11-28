using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using Translato.Core;
using static Translato.Native.Win32;

namespace Translato.Native;

public sealed class OverlayWindow : NativeWindow
{
    public event Action? Dismissed;

    public bool IsShown { get; private set; }

    public OverlayWindow()
    {
        Create("Translato.Overlay", WS_EX_LAYERED | WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE,
            WS_POPUP, new RECT(0, 0, 1, 1));
        ExcludeFromCapture(Handle);
        CursorId = IDC_HAND;
    }

    public void Hide()
    {
        if (!IsShown) return;
        ShowWindow(Handle, SW_HIDE);
        IsShown = false;
    }

    public void Show(RECT monitor, RECT area, IReadOnlyList<TextBlock> blocks, bool clickThrough, OverlayStyle style) =>
        Present(monitor, clickThrough, g => RenderLabels(g, blocks, area.Left - monitor.Left, area.Top - monitor.Top, style));

    public void Present(RECT bounds, bool clickThrough, Action<Graphics> draw)
    {
        int w = Math.Max(1, bounds.Width), h = Math.Max(1, bounds.Height);
        var monitor = bounds;
        using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.FromArgb(clickThrough ? 0 : 1, 0, 0, 0));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            draw(g);
        }
        if (Environment.GetEnvironmentVariable("TRANSLATO_DUMP_OVERLAY") is { Length: > 0 } dumpDir)
        {
            try
            {
                bmp.Save(Path.Combine(dumpDir, $"overlay-{DateTime.Now:HHmmss-fff}.png"));
            }
            catch
            {
            }
        }

        if (clickThrough) AddExStyle(Handle, WS_EX_TRANSPARENT);
        else RemoveExStyle(Handle, WS_EX_TRANSPARENT);

        IntPtr hBitmap = bmp.GetHbitmap(Color.FromArgb(0));
        IntPtr screenDc = GetDC(IntPtr.Zero);
        IntPtr memDc = CreateCompatibleDC(screenDc);
        IntPtr old = SelectObject(memDc, hBitmap);
        try
        {
            var size = new SIZE { CX = w, CY = h };
            var src = new POINT();
            var dst = new POINT { X = monitor.Left, Y = monitor.Top };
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
        SetWindowPos(Handle, HWND_TOPMOST, monitor.Left, monitor.Top, w, h, SWP_NOACTIVATE | SWP_SHOWWINDOW);
        IsShown = true;
    }

    public static void RenderLabels(Graphics g, IEnumerable<TextBlock> blocks, int ox, int oy, OverlayStyle style)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        foreach (var b in blocks) DrawLabel(g, b, ox, oy, style);
    }

    private static Bitmap? _previewScene;

    private static Bitmap? PreviewScene
    {
        get
        {
            if (_previewScene != null) return _previewScene;
            var path = Path.Combine(AppContext.BaseDirectory, "Assets", "PreviewScene.jpg");
            if (File.Exists(path)) _previewScene = new Bitmap(path);
            return _previewScene;
        }
    }

    public static Bitmap RenderPreview(OverlayStyle style, int width, int height, string original, string? translated)
    {
        var bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;

        if (PreviewScene is { } scene)
        {
            float k = Math.Max((float)width / scene.Width, (float)height / scene.Height);
            float sw = scene.Width * k, sh = scene.Height * k;
            g.DrawImage(scene, (width - sw) / 2, (height - sh) / 2, sw, sh);
        }
        else
        {
            using var sky = new LinearGradientBrush(new Rectangle(0, 0, width, height), Color.FromArgb(39, 72, 110), Color.FromArgb(20, 37, 30), 90f);
            g.FillRectangle(sky, 0, 0, width, height);
        }

        float fontPx = Math.Max(12, width / 20f);
        using var family = new FontFamily("Segoe UI");
        using var fmt = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center };
        using var font = new Font(family, fontPx, FontStyle.Bold, GraphicsUnit.Pixel);
        float maxW = width * 0.86f, outlinePx = Math.Max(2, fontPx / 7);
        var size = g.MeasureString(original, font, new SizeF(maxW, height), fmt);
        var layout = new RectangleF((width - maxW) / 2, height - size.Height * 1.25f - height * 0.13f, maxW, size.Height * 1.3f);
        RectangleF textRect;
        using (var path = new GraphicsPath())
        {
            path.AddString(original, family, (int)FontStyle.Bold, fontPx, layout, fmt);
            var bounds = path.GetBounds();
            textRect = RectangleF.Inflate(bounds, outlinePx, outlinePx);
            using var pen = new Pen(Color.Black, outlinePx) { LineJoin = LineJoin.Round };
            g.DrawPath(pen, path);
            g.FillPath(Brushes.White, path);
        }

        if (translated != null)
        {
            int lines = Math.Max(1, (int)Math.Round(size.Height / font.GetHeight(g)));
            var block = new TextBlock
            {
                Text = original, Translation = translated, Lines = lines,
                X0 = textRect.X, Y0 = textRect.Y, X1 = textRect.Right, Y1 = textRect.Bottom,
                LineHeight = fontPx / 0.92, FontHeight = fontPx / 0.92, Align = TextAlign.Center,
                RoomRight = width - textRect.X - 8, RoomLeft = textRect.Right - 8, RoomDown = height - textRect.Y - 8 - style.Outline * 2,
                SampledBack = AverageColor(bmp, Rectangle.Round(RectangleF.Inflate(textRect, fontPx * 0.4f, fontPx * 0.3f))),
                SampledFore = Color.White,
            };
            DrawLabel(g, block, 0, 0, style);
        }
        return bmp;
    }

    private static Color AverageColor(Bitmap bmp, Rectangle r)
    {
        r.Intersect(new Rectangle(0, 0, bmp.Width, bmp.Height));
        long sr = 0, sg = 0, sb = 0, n = 0;
        for (int y = r.Top; y < r.Bottom; y += 3)
            for (int x = r.Left; x < r.Right; x += 3)
            {
                var c = bmp.GetPixel(x, y);
                if (c.R > 235 && c.G > 235 && c.B > 235) continue;
                sr += c.R; sg += c.G; sb += c.B; n++;
            }
        return n == 0 ? Color.Black : Color.FromArgb((int)(sr / n), (int)(sg / n), (int)(sb / n));
    }

    public static RectangleF DrawLabel(Graphics g, TextBlock b, int ox, int oy, OverlayStyle st)
    {
        float outline = (float)Math.Clamp(st.Outline, 0, 8);
        float padX = 5 + outline, padY = 3 + outline / 2;
        double grow = Math.Max(3, b.LineHeight * 0.22);
        double bw = b.Width + 2 * grow, bh = b.Height + 2 * grow;
        double fh = b.FontHeight > 0 ? b.FontHeight : b.LineHeight;
        float baseSize = (float)Math.Clamp(fh * 0.92 * st.FontScale, 10, 120);
        float size = baseSize;

        double spaceRight = Math.Max(0, b.RoomRight - b.Width), spaceLeft = Math.Max(0, b.RoomLeft - b.Width);
        double avail = b.Align switch
        {
            TextAlign.Right => bw + spaceLeft,
            TextAlign.Center => bw + 2 * Math.Min(spaceLeft, spaceRight),
            _ => bw + spaceRight,
        };
        double limit = Math.Max(20, avail - 2 * padX);
        double maxH = Math.Max(b.RoomDown + grow, bh);

        var text = string.IsNullOrWhiteSpace(b.Translation) ? b.Text : b.Translation;
        var family = FontRegistry.Get(st.FontFamily);
        var style = FontRegistry.SafeStyle(family, st.Bold ? FontStyle.Bold : FontStyle.Regular);
        using var format = new StringFormat(StringFormat.GenericTypographic) { Trimming = StringTrimming.None };
        format.FormatFlags &= ~StringFormatFlags.NoWrap;
        format.Alignment = b.Align switch { TextAlign.Right => StringAlignment.Far, TextAlign.Center => StringAlignment.Center, _ => StringAlignment.Near };

        Font font = new(family, size, style, GraphicsUnit.Pixel);
        void Resize(float s)
        {
            font.Dispose();
            font = new Font(family, s, style, GraphicsUnit.Pixel);
        }
        SizeF Measure(double wrap) => g.MeasureString(text, font, new SizeF((float)wrap, 100000), format);
        double LongestWord() => text.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(word => (double)g.MeasureString(word, font, 100000, format).Width + 2).DefaultIfEmpty(0).Max();

        double wrapW;
        SizeF ms;
        if (b.Lines <= 1)
        {
            while (true)
            {
                ms = Measure(100000);
                if (ms.Width <= limit || size <= baseSize * 0.75f || size <= 10) break;
                size -= 1;
                Resize(size);
            }
            wrapW = ms.Width <= limit ? ms.Width + 2 : Math.Max(limit, LongestWord());
        }
        else
        {
            wrapW = Math.Max(Math.Min(bw - 2 * padX, limit), LongestWord());
        }
        ms = Measure(wrapW);
        while (ms.Height + 2 * padY > maxH && wrapW < limit)
        {
            wrapW = Math.Min(limit, wrapW * 1.3);
            ms = Measure(wrapW);
        }
        while (ms.Height + 2 * padY > maxH && size > 10)
        {
            size -= 1;
            Resize(size);
            wrapW = Math.Max(Math.Min(wrapW, limit), LongestWord());
            ms = Measure(wrapW);
        }

        float inset = (float)Math.Min(Math.Clamp(st.CornerRadius, 0, 16) * 0.35, Math.Min(bw, bh) / 4);
        float w = (float)Math.Max(ms.Width + 2 * padX, bw + 2 * inset);
        float h = (float)Math.Max(ms.Height + 2 * padY, bh + 2 * inset);
        float x = b.Align switch
        {
            TextAlign.Right => (float)(b.X1 + grow + inset - w),
            TextAlign.Center => (float)(b.CenterX - w / 2),
            _ => (float)(b.X0 - grow - inset),
        } + ox;
        float y = (float)(b.Y0 - grow - inset) + oy;
        var rect = new RectangleF(x, y, w, h);

        var back = OverlayStyle.ParseColor(st.BackColor, Color.FromArgb(0x1C, 0x1C, 0x1F));
        int alpha = (int)Math.Clamp(st.BackOpacity * 255, 0, 255);
        bool native = st.MatchColors && b.SampledBack is not null;
        if (native)
        {
            back = b.SampledBack!.Value;
            alpha = 255;
        }
        bool darkBack = back.GetBrightness() < 0.5f;
        if (alpha > 2)
        {
            float radius = (float)Math.Clamp(st.CornerRadius, 0, Math.Min(w, h) / 2);
            using var path = RoundedRect(rect, radius);
            using (var bg = new SolidBrush(Color.FromArgb(alpha, back))) g.FillPath(bg, path);
            if (st.Border && !native)
            {
                var edge = darkBack ? Color.FromArgb(alpha * 40 / 255, 255, 255, 255) : Color.FromArgb(alpha * 40 / 255, 0, 0, 0);
                using var pen = new Pen(edge, 1);
                g.DrawPath(pen, path);
            }
        }

        var fore = b.Failed
            ? (darkBack || alpha < 128 ? Color.FromArgb(255, 0xFF, 0xB4, 0xB4) : Color.FromArgb(255, 0xB0, 0x00, 0x20))
            : native && b.SampledFore is { } sf ? sf
            : OverlayStyle.ParseColor(st.TextColor, Color.White);
        var textRect = new RectangleF(x + padX, y + (h - ms.Height) / 2, w - 2 * padX + 2, ms.Height + 2);
        float shadowOffset = Math.Max(1f, size * 0.06f);

        if (outline > 0 || st.Shadow)
        {
            using var path = new GraphicsPath();
            path.AddString(text, font.FontFamily, (int)style, size, textRect, format);
            if (st.Shadow)
            {
                using var shadow = (GraphicsPath)path.Clone();
                using var shift = new Matrix();
                shift.Translate(shadowOffset, shadowOffset);
                shadow.Transform(shift);
                using var sb = new SolidBrush(Color.FromArgb(150, 0, 0, 0));
                if (outline > 0)
                {
                    using var spen = new Pen(Color.FromArgb(150, 0, 0, 0), outline * 2) { LineJoin = LineJoin.Round };
                    g.DrawPath(spen, shadow);
                }
                g.FillPath(sb, shadow);
            }
            if (outline > 0)
            {
                using var pen = new Pen(OverlayStyle.ParseColor(st.OutlineColor, Color.Black), outline * 2) { LineJoin = LineJoin.Round };
                g.DrawPath(pen, path);
            }
            using var fb = new SolidBrush(fore);
            g.FillPath(fb, path);
        }
        else
        {
            using var fb = new SolidBrush(fore);
            g.DrawString(text, font, fb, textRect, format);
        }
        font.Dispose();
        return rect;
    }

    private static GraphicsPath RoundedRect(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d < 1)
        {
            p.AddRectangle(r);
            return p;
        }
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
            case WM_RBUTTONDOWN:
                Dismissed?.Invoke();
                return IntPtr.Zero;
            case WM_LBUTTONUP:
            case WM_RBUTTONUP:
                return IntPtr.Zero;
        }
        return base.WndProc(msg, w, l);
    }
}
