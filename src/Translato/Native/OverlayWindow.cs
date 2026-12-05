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
        SeparateX(g, labels, style);
        Separate(g, labels, style);
        foreach (var l in labels) Paint(g, l, ox, oy, style, paintText: false);
        foreach (var l in labels) Paint(g, l, ox, oy, style, paintBack: false);
    }

    private static float InkTop(Label l) => l.Rect.Y + (l.Rect.Height - l.Ms.Height) / 2 + 0.28f * l.Size;

    private static float InkBottom(Label l) => l.Rect.Y + (l.Rect.Height + l.Ms.Height) / 2 - 0.03f * l.Size;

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
            if (target < a.Size || (candidate.Ms.Height <= a.Ms.Height * 1.3f && candidate.Ms.Height / target <= a.Ms.Height / a.Size * 1.15f))
                labels[i] = candidate;
        }
    }

    private static void SeparateX(Graphics g, List<Label> labels, OverlayStyle style)
    {
        static bool Row(Label a, Label b) =>
            Math.Min(a.B.Y1, b.B.Y1) - Math.Max(a.B.Y0, b.B.Y0) > 0.4 * Math.Min(a.B.LineHeight, b.B.LineHeight);
        foreach (int i in Enumerable.Range(0, labels.Count).OrderBy(i => labels[i].B.X0).ToList())
        {
            int next = Enumerable.Range(0, labels.Count)
                .Where(j => j != i && labels[j].B.X0 >= labels[i].B.X1 - 2 && Row(labels[i], labels[j]))
                .OrderBy(j => labels[j].B.X0).DefaultIfEmpty(-1).First();
            if (next < 0) continue;
            var a = labels[i];
            var b = labels[next];
            if (a.Rect.Right <= b.Rect.Left - 2) continue;
            float mid = (float)(a.B.X1 + b.B.X0) / 2;
            if (a.Rect.Right > mid - 1)
                labels[i] = a = Fit(g, a.B, style, floor: Math.Max(9, a.Base * 0.7f), maxWidth: mid - 2 - a.Rect.Left);
            if (b.Rect.Left < mid + 1)
                labels[next] = b = Fit(g, b.B, style, floor: Math.Max(9, b.Base * 0.7f), maxWidth: b.Rect.Right - mid - 2);
            float d = a.Rect.Right + 2 - b.Rect.Left;
            if (d > 0)
            {
                var moved = b.Rect with { X = b.Rect.X + d };
                if (!labels.Where((o, k) => k != i && k != next).Any(o => o.Rect.IntersectsWith(moved)))
                    labels[next] = b with { Rect = moved };
            }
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
                if (lower.B.Y0 < upper.B.CenterY) continue;
                if (Math.Min(upper.Rect.Right, lower.Rect.Right) - Math.Max(upper.Rect.Left, lower.Rect.Left) <= 2) continue;
                float over = InkBottom(upper) - InkTop(lower) + 1;
                if (over <= 1) continue;
                if (upper.B.Lines > 1 && upper.Size > upper.Base * 0.6f + 0.5f)
                {
                    var tighter = Fit(g, upper.B, style, floor: Math.Max(10, upper.Base * 0.6f), maxHeight: lower.Rect.Top - upper.Rect.Top);
                    tighter = tighter with { Rect = tighter.Rect with { Y = upper.Rect.Y } };
                    if (tighter.Rect.Bottom < upper.Rect.Bottom)
                    {
                        labels[j] = upper = tighter;
                        over = InkBottom(upper) - InkTop(lower) + 1;
                        if (over <= 1) continue;
                    }
                }
                labels[i] = lower with { Rect = lower.Rect with { Y = lower.Rect.Y + over + 1 + 0.2f * Math.Min(upper.Size, lower.Size) } };
            }
        }
    }

    public sealed record PreviewScene(string Asset, string Original, string SampleKey, RectangleF Box, int Lines, float Em);

    public static readonly PreviewScene RdrScene = new("PreviewRdr.jpg", "Arthur: It would mean a lot to me…",
        "set.preview.sample.rdr", new RectangleF(0.296f, 0.911f, 0.413f, 0.038f), 1, 0.0258f);

    public static readonly PreviewScene LisScene = new("PreviewLis.jpg", "分かった 信じる。 だってあたしは 何があってもマックスの親友だからな",
        "set.preview.sample.lis", new RectangleF(0.0705f, 0.8196f, 0.862f, 0.1488f), 2, 0.0307f);

    public static PreviewScene PreviewFor(string uiLang) => uiLang is "ru" or "uk" or "ja" ? RdrScene : LisScene;

    private static readonly Dictionary<string, Bitmap?> _sceneImages = [];

    private static Bitmap? SceneImage(string asset)
    {
        if (_sceneImages.TryGetValue(asset, out var cached)) return cached;
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", asset);
        return _sceneImages[asset] = File.Exists(path) ? new Bitmap(path) : null;
    }

    public static Bitmap RenderPreview(OverlayStyle style, int width, int height, PreviewScene scene, string? translated)
    {
        var bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;

        if (SceneImage(scene.Asset) is { } image) g.DrawImage(image, 0, 0, width, height);
        else
        {
            using var sky = new LinearGradientBrush(new Rectangle(0, 0, width, height), Color.FromArgb(39, 72, 110), Color.FromArgb(20, 37, 30), 90f);
            g.FillRectangle(sky, 0, 0, width, height);
        }

        if (translated != null)
        {
            float fontPx = scene.Em * width;
            var box = new RectangleF(scene.Box.X * width, scene.Box.Y * height, scene.Box.Width * width, scene.Box.Height * height);
            var block = new TextBlock
            {
                Text = scene.Original, Translation = translated, Lines = scene.Lines,
                X0 = box.X, Y0 = box.Y, X1 = box.Right, Y1 = box.Bottom,
                LineHeight = box.Height / scene.Lines, FontHeight = fontPx, Align = TextAlign.Center,
                RoomRight = width - box.X - 8, RoomLeft = box.Right - 8, RoomDown = height - box.Y - 8 - style.Outline * 2,
                SampledBack = AverageColor(bmp, Rectangle.Round(RectangleF.Inflate(box, fontPx * 0.4f, fontPx * 0.3f))),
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

    private static Label Fit(Graphics g, TextBlock b, OverlayStyle st, float? floor = null, float? fixedSize = null, double? maxHeight = null, double? maxWidth = null)
    {
        float outline = (float)Math.Clamp(st.Outline, 0, 8);
        float padX = 5 + outline, padY = 3 + outline / 2;
        double grow = Math.Max(3, b.LineHeight * 0.22);
        double bw = b.Width + 2 * grow, bh = b.Height + 2 * grow;
        double fh = b.FontHeight > 0 ? b.FontHeight : b.LineHeight;
        var family = FontRegistry.Get(st.FontFamily);
        var style = FontRegistry.SafeStyle(family, st.Bold ? FontStyle.Bold : FontStyle.Regular);
        if (b.Lines <= 1 && b.Text.Trim().Length >= 3)
        {
            using var probe = new Font(family, 100, FontRegistry.SafeStyle(family, FontStyle.Regular), GraphicsUnit.Pixel);
            using var typo = new StringFormat(StringFormat.GenericTypographic);
            float per = g.MeasureString(b.Text.Trim(), probe, 100000, typo).Width / 100;
            if (per > 0) fh = Math.Min(fh, Math.Max(b.Width / per * 1.2, 0.5 * fh));
        }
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
        if (maxWidth != null) avail = Math.Min(avail, maxWidth.Value);
        double limit = Math.Max(20, avail - 2 * padX);
        double maxH = maxHeight ?? Math.Max(b.RoomDown + grow, bh);

        var text = string.IsNullOrWhiteSpace(b.Translation) ? b.Text : b.Translation;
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
                if (fixedSize != null || ms.Width <= limit || size <= (maxWidth != null ? minSize : Math.Max(minSize, baseSize * 0.75f))) break;
                size = Math.Max(minSize, size - 0.5f);
                Resize(size);
            }
            while (fixedSize == null && ms.Width > limit && size > Math.Max(11, baseSize * 0.6f) && LongestWord() > limit)
            {
                size -= 0.5f;
                Resize(size);
                ms = Measure(100000);
            }
            while (fixedSize == null && ms.Width > limit && size > Math.Max(11, baseSize * 0.6f) && Measure(limit).Height + 2 * padY > maxH)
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

    private static void Paint(Graphics g, Label l, int ox, int oy, OverlayStyle st, bool paintBack = true, bool paintText = true)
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
        if (alpha > 2 && paintBack)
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

        if (!paintText) return;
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
