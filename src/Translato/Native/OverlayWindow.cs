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
        HideOverlayFromCapture(Handle);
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
        var labels = blocks.Select(b => Fit(g, b, style)).ToList();
        Harmonize(g, labels, style);
        Separate(g, labels, style);
        foreach (var l in labels) Paint(g, l, ox, oy, style);
    }

    private static void Harmonize(Graphics g, List<Label> labels, OverlayStyle style)
    {
        var fitted = labels.ToList();
        for (int i = 0; i < labels.Count; i++)
        {
            var a = fitted[i];
            if (a.B.Lines > 1) continue;
            double tol = Math.Max(4, 0.6 * a.B.LineHeight);
            var sizes = fitted.Where(o => o.B.Lines <= 1 && o.Base / a.Base is >= 0.85f and <= 1.18f &&
                (Math.Abs(o.B.X0 - a.B.X0) <= tol || Math.Abs(o.B.X1 - a.B.X1) <= tol || Math.Abs(o.B.CenterX - a.B.CenterX) <= tol ||
                 Math.Min(o.B.Y1, a.B.Y1) - Math.Max(o.B.Y0, a.B.Y0) > 0.4 * Math.Min(o.B.LineHeight, a.B.LineHeight)))
                .Select(o => o.Size).OrderBy(v => v).ToList();
            if (sizes.Count < 2) continue;
            float target = sizes[sizes.Count / 2];
            if (Math.Abs(target - a.Size) < 0.5f) continue;
            var candidate = Fit(g, a.B, style, fixedSize: target);
            if (target < a.Size || candidate.Ms.Height <= a.Ms.Height * 1.3f) labels[i] = candidate;
        }
    }

    private static void Separate(Graphics g, List<Label> labels, OverlayStyle style)
    {
        var order = Enumerable.Range(0, labels.Count).OrderBy(i => labels[i].B.Y0).ToList();
        for (int k = 0; k < order.Count; k++)
        {
            int i = order[k];
            for (int m = 0; m < k; m++)
            {
                int j = order[m];
                var upper = labels[j];
                var lower = labels[i];
                if (lower.B.Y0 < upper.B.Y1 - 2) continue;
                if (Math.Min(upper.Rect.Right, lower.Rect.Right) - Math.Max(upper.Rect.Left, lower.Rect.Left) <= 2) continue;
                float over = upper.Rect.Bottom - lower.Rect.Top;
                if (over <= 1) continue;
                if (upper.B.Lines > 1 && upper.Size > upper.Base * 0.6f + 0.5f)
                {
                    var tighter = Fit(g, upper.B, style, floor: Math.Max(10, upper.Base * 0.6f), maxHeight: lower.Rect.Top - upper.Rect.Top);
                    if (tighter.Rect.Bottom < upper.Rect.Bottom)
                    {
                        labels[j] = upper = tighter;
                        over = upper.Rect.Bottom - lower.Rect.Top;
                        if (over <= 1) continue;
                    }
                }
                labels[i] = lower with { Rect = lower.Rect with { Y = lower.Rect.Y + over + 1 } };
            }
        }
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
                LineHeight = fontPx, FontHeight = fontPx, Align = TextAlign.Center,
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
        var l = Fit(g, b, st);
        Paint(g, l, ox, oy, st);
        return l.Rect with { X = l.Rect.X + ox, Y = l.Rect.Y + oy };
    }

    private sealed record Label(TextBlock B, string Text, float Base, float Size, SizeF Ms, float PadX, RectangleF Rect);

    private static StringFormat LabelFormat(TextAlign align)
    {
        var format = new StringFormat(StringFormat.GenericTypographic) { Trimming = StringTrimming.None };
        format.FormatFlags &= ~StringFormatFlags.NoWrap;
        format.Alignment = align switch { TextAlign.Right => StringAlignment.Far, TextAlign.Center => StringAlignment.Center, _ => StringAlignment.Near };
        return format;
    }

    private static Label Fit(Graphics g, TextBlock b, OverlayStyle st, float? floor = null, float? fixedSize = null, double? maxHeight = null)
    {
        float outline = (float)Math.Clamp(st.Outline, 0, 8);
        float padX = 5 + outline, padY = 3 + outline / 2;
        double grow = Math.Max(3, b.LineHeight * 0.22);
        double bw = b.Width + 2 * grow, bh = b.Height + 2 * grow;
        double fh = b.FontHeight > 0 ? b.FontHeight : b.LineHeight;
        float baseSize = (float)Math.Clamp(fh * st.FontScale, 10, 120);
        float minSize = floor ?? Math.Min(baseSize, Math.Max(11, baseSize * (b.Lines <= 1 ? 0.8f : 0.72f)));
        float size = fixedSize ?? baseSize;

        double spaceRight = Math.Max(0, b.RoomRight - b.Width), spaceLeft = Math.Max(0, b.RoomLeft - b.Width);
        double avail = b.Align switch
        {
            TextAlign.Right => bw + spaceLeft,
            TextAlign.Center => bw + spaceLeft + spaceRight,
            _ => bw + spaceRight,
        };
        double limit = Math.Max(20, avail - 2 * padX);
        double maxH = maxHeight ?? Math.Max(b.RoomDown + grow, bh);

        var text = string.IsNullOrWhiteSpace(b.Translation) ? b.Text : b.Translation;
        var family = FontRegistry.Get(st.FontFamily);
        var style = FontRegistry.SafeStyle(family, st.Bold ? FontStyle.Bold : FontStyle.Regular);
        using var format = LabelFormat(b.Align);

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
                if (fixedSize != null || ms.Width <= limit || size <= Math.Max(minSize, baseSize * 0.75f)) break;
                size -= 0.5f;
                Resize(size);
            }
            while (fixedSize == null && ms.Width > limit && size > Math.Max(11, baseSize * 0.6f) && LongestWord() > limit)
            {
                size -= 0.5f;
                Resize(size);
                ms = Measure(100000);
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
        while (fixedSize == null && ms.Height + 2 > maxH && size > minSize)
        {
            size = Math.Max(minSize, size - 0.5f);
            Resize(size);
            wrapW = Math.Max(Math.Min(wrapW, limit), LongestWord());
            ms = Measure(wrapW);
        }
        font.Dispose();
        if (ms.Height + 2 * padY > maxH) padY = (float)Math.Max(1, (maxH - ms.Height) / 2);

        float inset = (float)Math.Min(Math.Clamp(st.CornerRadius, 0, 16) * 0.35, Math.Min(bw, bh) / 4);
        float w = (float)Math.Max(ms.Width + 2 * padX, bw + 2 * inset);
        float h = (float)Math.Max(ms.Height + 2 * padY, Math.Min(bh + 2 * inset, Math.Max(maxH, bh)));
        float x = b.Align switch
        {
            TextAlign.Right => (float)(b.X1 + grow + inset - w),
            TextAlign.Center => CenterIn(b.CenterX - w / 2, w, b.X0 - grow - spaceLeft, b.X1 + grow + spaceRight),
            _ => (float)(b.X0 - grow - inset),
        };
        float y = (float)(b.Y0 - grow - inset);
        return new Label(b, text, baseSize, size, ms, padX, new RectangleF(x, y, w, h));
    }

    private static float CenterIn(double x, double w, double lo, double hi) =>
        (float)(w >= hi - lo ? (lo + hi - w) / 2 : Math.Clamp(x, lo, hi - w));

    private static void Paint(Graphics g, Label l, int ox, int oy, OverlayStyle st)
    {
        var b = l.B;
        float outline = (float)Math.Clamp(st.Outline, 0, 8);
        var rect = l.Rect with { X = l.Rect.X + ox, Y = l.Rect.Y + oy };
        float x = rect.X, y = rect.Y, w = rect.Width, h = rect.Height, padX = l.PadX, size = l.Size;
        var ms = l.Ms;
        var text = l.Text;
        var family = FontRegistry.Get(st.FontFamily);
        var style = FontRegistry.SafeStyle(family, st.Bold ? FontStyle.Bold : FontStyle.Regular);
        using var format = LabelFormat(b.Align);
        using var font = new Font(family, size, style, GraphicsUnit.Pixel);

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
