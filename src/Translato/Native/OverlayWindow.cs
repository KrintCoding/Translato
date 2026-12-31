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
    public event Action? ShownChanged;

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
        ShownChanged?.Invoke();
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
        if (IsShown) return;
        IsShown = true;
        ShownChanged?.Invoke();
    }

    public static void RenderLabels(Graphics g, IEnumerable<TextBlock> blocks, int ox, int oy, OverlayStyle style)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        var labels = blocks.Select(b => Fit(g, b, style)).ToList();
        Harmonize(g, labels, style);
        SeparateX(g, labels, style);
        Separate(g, labels, style);
        AddOriginals(g, labels, ox, oy, style);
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
        var labels = new List<Label> { Fit(g, b, st) };
        AddOriginals(g, labels, ox, oy, st);
        var l = labels[0];
        Paint(g, l, ox, oy, st);
        return BackOf(l) with { X = BackOf(l).X + ox, Y = BackOf(l).Y + oy };
    }

    private sealed record Label(TextBlock B, string Text, float Base, float Size, SizeF Ms, float PadX, RectangleF Rect)
    {
        public string? Original { get; init; }
        public float OriginalSize { get; init; }
        public RectangleF OriginalRect { get; init; }
        public TextAlign OriginalAlign { get; init; }
        public RectangleF? Back { get; init; }
        public float DividerY { get; init; }
    }

    private sealed record Placement(List<int> Members, RectangleF Back, float Up, string Text, float Size, SizeF Ms, float Gap, TextAlign Align);

    private static int Weight(string text) => text.Length + text.Count(c => c is >= 'ぁ' and <= 'ヿ' or >= '一' and <= '鿿' or >= '가' and <= '힣');

    private static string Plain(string text) => string.Concat(text.Where(char.IsLetterOrDigit)).ToLowerInvariant();

    private static RectangleF BackOf(Label l) => l.Back ?? l.Rect;

    private static void AddOriginals(Graphics g, List<Label> labels, int ox, int oy, OverlayStyle style)
    {
        if (!style.ShowOriginal && !style.ShowRomaji) return;
        bool Wanted(Label l) => !l.B.Failed && l.B.Source(style).Length > 0 && (l.B.Under != null || Plain(l.B.Text) != Plain(l.Text));

        var cells = new HashSet<int>();
        foreach (var table in Tables(labels))
        {
            FillTable(g, labels, table, ox, oy, style, Wanted);
            cells.UnionWith(table.SelectMany(row => row));
        }

        bool AllFit(List<int> column)
        {
            var draft = labels.ToList();
            foreach (int i in column.Where(i => Wanted(labels[i])))
            {
                if (Place(g, draft, [i], ox, oy, style, out _) is not { } place) return false;
                Apply(draft, place);
            }
            return true;
        }

        var flowed = new HashSet<int>();
        var columns = Columns(labels, 2.4).Where(c => !c.Any(cells.Contains)).ToList();
        void FlowColumn(List<int> column)
        {
            if (column.Average(i => Weight(labels[i].B.Text)) < 18 || !column.Any(i => Wanted(labels[i])) ||
                !style.OriginalGrouped && AllFit(column)) return;
            foreach (var part in new[] { column, column[1..], column[..^1] })
                if (part.Count > 1 && Flow(g, labels, part, ox, oy, style, Wanted))
                {
                    flowed.UnionWith(part);
                    break;
                }
        }

        var done = new HashSet<List<int>>();
        foreach (var wide in Columns(labels, 4.5).Where(c => !c.Any(cells.Contains)))
        {
            var parts = columns.Where(c => c.All(wide.Contains)).ToList();
            var before = labels.ToList();
            foreach (var part in parts)
            {
                FlowColumn(part);
                done.Add(part);
            }
            if (parts.Any(p => p.Count == wide.Count) || wide.Average(i => Weight(labels[i].B.Text)) < 18 || wide.Any(i => labels[i].B.Untranslated.Any(o => o.X0 > labels[i].B.X1 && o.CenterY > labels[i].B.Y0 && o.CenterY < labels[i].B.Y1)) ||
                !wide.Any(i => !flowed.Contains(i) && Wanted(labels[i])) || !style.OriginalGrouped && AllFit(wide.Where(i => !flowed.Contains(i)).ToList())) continue;
            var after = labels.ToList();
            for (int i = 0; i < labels.Count; i++) labels[i] = before[i];
            if (Flow(g, labels, wide, ox, oy, style, Wanted)) flowed.UnionWith(wide);
            else for (int i = 0; i < labels.Count; i++) labels[i] = after[i];
        }
        foreach (var column in columns.Where(c => !done.Contains(c))) FlowColumn(column);

        float body = flowed.Count == 0 ? 0 : flowed.Max(i => labels[i].Base);
        bool Minor(Label l) => l.B.Lines <= 1 && Weight(l.B.Text.Trim()) < 20 && l.Base <= body * 1.3f;
        var groups = Enumerable.Range(0, labels.Count).Where(i => !flowed.Contains(i) && !cells.Contains(i) && Wanted(labels[i]) && !Minor(labels[i])).Select(i => new List<int> { i }).ToList();
        var stuck = new HashSet<List<int>>();
        while (groups.FirstOrDefault(m => !stuck.Contains(m) && Place(g, labels, m, ox, oy, style, out _) == null) is { } group)
        {
            Place(g, labels, group, ox, oy, style, out var blocker);
            var other = blocker < 0 ? null : groups.FirstOrDefault(m => m.Contains(blocker));
            if (other == null)
            {
                stuck.Add(group);
                continue;
            }
            groups.Remove(other);
            groups.Remove(group);
            groups.Add(group.Concat(other).OrderBy(i => labels[i].B.Y0).ToList());
        }

        bool Short(List<int> m) => m.Count == 1 || (m.Count <= 3 && m.Sum(i => labels[i].B.Lines) <= 5);
        var ready = groups.Where(m => !stuck.Contains(m) && Short(m)).ToList();
        ready.AddRange(groups.Where(m => !Short(m)).SelectMany(m => m).Where(i => labels[i].B.Lines > 1).Select(i => new List<int> { i }));
        ready = ready.OrderBy(m => labels[m[0]].B.Y0).ToList();
        var skipped = new HashSet<int>();
        while (true)
        {
            var draft = labels.ToList();
            foreach (var members in ready.Where(m => !m.Any(skipped.Contains)))
                if (Place(g, draft, members, ox, oy, style, out _) is { } place) Apply(draft, place);
            var has = Enumerable.Range(0, labels.Count).Where(i => draft[i].Back != null).ToHashSet();
            var uneven = Enumerable.Range(0, labels.Count).Where(i => has.Contains(i) && !flowed.Contains(i) && !cells.Contains(i) && !skipped.Contains(i) &&
                Enumerable.Range(0, labels.Count).Any(k => !has.Contains(k) && !cells.Contains(k) && Wanted(labels[k]) &&
                    (SameRow(labels[i], labels[k]) || columns.Any(c => c.Contains(i) && c.Contains(k))))).ToList();
            if (uneven.Count == 0)
            {
                for (int i = 0; i < labels.Count; i++) labels[i] = draft[i];
                return;
            }
            skipped.UnionWith(uneven);
        }
    }

    private static bool SameRow(Label a, Label b) =>
        a.Base / b.Base is >= 0.75f and <= 1.34f && Math.Abs(a.B.CenterY - b.B.CenterY) < 0.4 * Math.Min(a.B.LineHeight, b.B.LineHeight);

    private static bool Shares(double a0, double a1, double b0, double b1) =>
        Math.Min(a1, b1) - Math.Max(a0, b0) > 0.5 * Math.Min(a1 - a0, b1 - b0);

    private static List<List<List<int>>> Tables(List<Label> labels)
    {
        var chains = new List<List<int>>();
        foreach (int i in Enumerable.Range(0, labels.Count).OrderBy(i => labels[i].B.Y0))
        {
            var b = labels[i].B;
            var chain = chains.FirstOrDefault(c =>
            {
                var o = labels[c[^1]].B;
                double tol = Math.Max(4, 0.6 * b.LineHeight);
                return labels[i].Base / labels[c[^1]].Base is >= 0.75f and <= 1.34f && b.Y0 > o.Y1 && b.Y0 - o.Y1 < 4.5 * Math.Max(b.LineHeight, o.LineHeight) &&
                    (c.Any(k => Math.Abs(labels[k].B.X0 - b.X0) <= tol) || c.Any(k => Math.Abs(labels[k].B.X1 - b.X1) <= tol) ||
                     Math.Min(b.X1, c.Max(k => labels[k].B.X1)) - Math.Max(b.X0, c.Min(k => labels[k].B.X0)) > 0.9 * b.Width && c.Count == 1 ||
                     c.Count == 1 && Math.Min(b.X1, o.X1) - Math.Max(b.X0, o.X0) > 0.9 * o.Width);
            });
            if (chain != null) chain.Add(i);
            else chains.Add([i]);
        }
        chains = chains.Where(c => c.Count >= 3).ToList();

        bool Beside(List<int> a, List<int> c)
        {
            int pairs = 0;
            foreach (int i in a)
            {
                var near = c.Where(k => Shares(labels[i].B.Y0, labels[i].B.Y1, labels[k].B.Y0, labels[k].B.Y1)).ToList();
                if (near.Count > 1) return false;
                pairs += near.Count;
            }
            return pairs >= 3 && pairs >= 0.7 * Math.Max(a.Count, c.Count);
        }

        var tables = new List<List<List<int>>>();
        while (chains.Count > 0)
        {
            var joined = new List<List<int>> { chains[0] };
            chains.RemoveAt(0);
            while (chains.FirstOrDefault(c => joined.Any(j => Beside(j, c) && Beside(c, j))) is { } next)
            {
                chains.Remove(next);
                joined.Add(next);
            }
            if (joined.Count < 2) continue;
            var rows = new List<List<int>>();
            foreach (int i in joined.SelectMany(c => c).OrderBy(i => labels[i].B.Y0))
            {
                var b = labels[i].B;
                var row = rows.FirstOrDefault(r => r.Any(k => Shares(b.Y0, b.Y1, labels[k].B.Y0, labels[k].B.Y1)));
                if (row != null) row.Add(i);
                else rows.Add([i]);
            }
            bool Clash(List<int> r) => r.Any(i => r.Any(k => k != i && labels[i].B.X0 < labels[k].B.X1 && labels[k].B.X0 < labels[i].B.X1));
            bool Crossed(List<int> r, List<int> below) => r.Max(i => labels[i].B.Y1) > below.Min(i => labels[i].B.Y0);
            double x0 = rows.Min(r => r.Min(i => labels[i].B.X0)) - 4, x1 = rows.Max(r => r.Max(i => labels[i].B.X1)) + 4;
            float body = labels[rows[^1][0]].Base;
            var free = Enumerable.Range(0, labels.Count).Where(i => !rows.Any(r => r.Contains(i)) && labels[i].B.X0 >= x0 && labels[i].B.X1 <= x1 &&
                labels[i].Base / body is >= 0.75f and <= 1.34f).ToList();
            foreach (int i in free.ToList())
                if (rows.FirstOrDefault(r => r.Any(k => Shares(labels[i].B.Y0, labels[i].B.Y1, labels[k].B.Y0, labels[k].B.Y1)) && !Clash([.. r, i])) is { } same)
                {
                    same.Add(i);
                    free.Remove(i);
                }
            double first = rows[0].Min(i => labels[i].B.Y0);
            var above = free.Where(i => labels[i].B.Y1 < first && first - labels[i].B.Y1 < 3 * labels[i].B.LineHeight).OrderByDescending(i => labels[i].B.Y0).ToList();
            var head = above.Where(i => Shares(labels[i].B.Y0, labels[i].B.Y1, labels[above[0]].B.Y0, labels[above[0]].B.Y1)).ToList();
            if (head.Count > 1 && !Clash(head)) rows.Insert(0, head);
            if (rows.Any(Clash) || rows.Zip(rows.Skip(1), Crossed).Any(x => x)) continue;
            tables.Add(rows);
        }
        return tables;
    }

    private static void FillTable(Graphics g, List<Label> labels, List<List<int>> rows, int ox, int oy, OverlayStyle style, Func<Label, bool> wanted)
    {
        var screen = g.VisibleClipBounds;
        var all = rows.SelectMany(r => r).ToHashSet();
        var family = FontRegistry.Get(style.FontFamily);
        var mainStyle = FontRegistry.SafeStyle(family, style.Bold ? FontStyle.Bold : FontStyle.Regular);
        var smallStyle = FontRegistry.SafeStyle(family, FontStyle.Regular);
        float padY = 2 + (float)Math.Clamp(style.Outline, 0, 8) / 2;

        Label? Cell(int i, double top, double bottom, float scale, double extra, bool both)
        {
            var l = labels[i];
            var b = l.B;
            double grow = Math.Max(3, b.LineHeight * 0.22);
            double left = screen.Left - ox + 2, right = screen.Right - ox - 2;
            var column = all.Where(k => labels[k].B.X0 < b.X1 && labels[k].B.X1 > b.X0).ToList();
            var sides = all.Except(column).Select(k => labels[k].B)
                .Concat(labels.Where((_, k) => !all.Contains(k)).Select(o => o.B).Concat(b.Untranslated).Where(o => o.Y0 < bottom && o.Y1 > top));
            foreach (var o in sides)
            {
                if (o.X0 >= b.X1) right = Math.Min(right, o.X0 - 12);
                else if (o.X1 <= b.X0) left = Math.Max(left, o.X1 + 8);
            }
            if (!all.Any(k => labels[k].B.X0 >= b.X1 && !column.Contains(k))) right = Math.Min(right, column.Max(k => labels[k].B.X1) + grow + l.PadX + extra);
            foreach (var (y0, y1, x0, x1) in labels.Where((_, k) => !all.Contains(k)).Select(BackOf).Select(r => ((double)r.Top, (double)r.Bottom, (double)r.Left, (double)r.Right))
                .Concat(b.Untranslated.Select(o => (o.Y0, o.Y1, o.X0, o.X1))))
            {
                if (x0 >= b.X1 || x1 <= b.X0) continue;
                if ((y0 + y1) / 2 < b.CenterY) top = Math.Max(top, y1 + 1);
                else bottom = Math.Min(bottom, y0 - 1);
            }

            double near = Math.Max(4, 0.6 * b.LineHeight);
            double x = column.Select(k => labels[k].B.X0).Where(v => Math.Abs(v - b.X0) <= near).Min() - grow - 2;
            double end = column.Select(k => labels[k].B.X1).Where(v => Math.Abs(v - b.X1) <= near).Max() + grow + 2;
            double room = b.Align switch
            {
                TextAlign.Right => end - left,
                TextAlign.Center => 2 * Math.Min(b.CenterX - left, right - b.CenterX),
                _ => right - x,
            };
            float wrap = (float)Math.Max(room, b.Width) - 2 * l.PadX;
            float size = Math.Max(Math.Min(l.Base, 11), l.Base * scale), small = Math.Min(size, Math.Max(10f, size * 0.8f));
            using var format = LabelFormat(b.Align, l.Text);
            using var font = new Font(family, size, mainStyle, GraphicsUnit.Pixel);
            using var smallFont = new Font(family, small, smallStyle, GraphicsUnit.Pixel);
            if (l.Text.Split(' ').Any(w => g.MeasureString(w, font, 100000, format).Width > wrap)) return null;
            var ms = g.MeasureString(l.Text, font, new SizeF(wrap, 100000), format);
            var original = b.Source(style);
            var oms = both ? g.MeasureString(original, smallFont, new SizeF(wrap, 100000), format) : SizeF.Empty;
            float height = ms.Height + oms.Height + 2 * padY;
            if (height > bottom - top) return null;

            float h = (float)Math.Min(bottom - top, Math.Max(height, b.Height + 2 * grow));
            double cover = b.Align switch { TextAlign.Right => end - b.X0 + grow + 2, TextAlign.Center => b.Width + 2 * grow + 4, _ => b.X1 + grow + 2 - x };
            float w = (float)Math.Max(Math.Max(ms.Width, oms.Width) + 2 * l.PadX + 2, cover);
            float px = (float)(b.Align switch { TextAlign.Right => end - w, TextAlign.Center => b.CenterX - w / 2, _ => x });
            float py = (float)Math.Clamp(b.CenterY - h / 2, top, Math.Max(top, bottom - h)), y = py + (h - ms.Height - oms.Height) / 2;
            var cell = l with { Size = size, Ms = ms, Rect = new RectangleF(px, y, w, ms.Height), Back = new RectangleF(px, py, w, h) };
            return !both ? cell : cell with
            {
                Original = original, OriginalSize = small, OriginalAlign = b.Align,
                OriginalRect = new RectangleF(px + l.PadX, y + ms.Height, w - 2 * l.PadX + 2, oms.Height + 2),
            };
        }

        double Top(int r) => r == 0 ? screen.Top - oy : (rows[r - 1].Max(i => labels[i].B.Y1) + rows[r].Min(i => labels[i].B.Y0)) / 2 + 1;
        double Bottom(int r) => r == rows.Count - 1 ? screen.Bottom - oy : (rows[r].Max(i => labels[i].B.Y1) + rows[r + 1].Min(i => labels[i].B.Y0)) / 2 - 1;

        int RowOf(int i) => rows.FindIndex(r => r.Contains(i));
        Label? Try(int i, float scale, int steps, bool both)
        {
            int r = RowOf(i);
            for (int step = 0; step <= steps; step++)
                if (Cell(i, Top(r), Bottom(r), scale, step * 2 * labels[i].B.LineHeight, both) is { } fit) return fit;
            return null;
        }

        float[] scales = [1f, 0.95f, 0.9f, 0.85f, 0.8f, 0.75f];
        var wish = all.Where(i => wanted(labels[i])).ToList();
        float common = scales.FirstOrDefault(x => wish.Count(i => Try(i, x, 1, true) != null) >= 0.55 * wish.Count);
        if (common == 0) return;
        var filled = new Dictionary<int, Label>();
        int missing = 0;
        foreach (int i in all)
        {
            bool both = wanted(labels[i]);
            var smaller = scales.Where(x => x <= common).ToList();
            var cell = smaller.Select(x => Try(i, x, 1, both)).FirstOrDefault(c => c != null) ?? smaller.Select(x => Try(i, x, 12, both)).FirstOrDefault(c => c != null);
            if (cell == null && both)
            {
                missing++;
                cell = smaller.Select(x => Try(i, x, 12, false)).FirstOrDefault(c => c != null);
            }
            if (cell == null) return;
            filled[i] = cell;
        }
        if (missing > 0.3 * wish.Count) return;
        foreach (var (i, cell) in filled) labels[i] = cell;
    }

    private static List<List<int>> Columns(List<Label> labels, double reach)
    {
        var columns = new List<List<int>>();
        foreach (int i in Enumerable.Range(0, labels.Count).OrderBy(i => labels[i].B.Y0))
        {
            var l = labels[i];
            var column = columns.FirstOrDefault(c => labels[c[^1]] is var o && Neighbours(l, o) &&
                l.B.CenterY > o.B.Y1 && l.B.Y0 - o.B.Y1 < reach * Math.Min(l.B.LineHeight, o.B.LineHeight));
            if (column != null) column.Add(i);
            else columns.Add([i]);
        }
        return columns.Where(c => c.Count > 1).ToList();
    }

    private static bool Flow(Graphics g, List<Label> labels, List<int> column, int ox, int oy, OverlayStyle style, Func<Label, bool> wanted)
    {
        var union = column.Select(i => labels[i].Rect).Aggregate(RectangleF.Union);
        if (column.Any(i => labels[i].B.Lines > 1))
        {
            float edge = column.Max(i => (float)(labels[i].B.X1 + Math.Max(3, labels[i].B.LineHeight * 0.22)) + labels[i].PadX);
            if (edge < union.Right) union = RectangleF.FromLTRB(union.Left, union.Top, edge, union.Bottom);
        }
        double firstY = labels[column[0]].B.Y0, lastY = labels[column[^1]].B.Y1;
        if (labels.Where((_, k) => !column.Contains(k)).Any(o => Across(BackOf(o)) && o.B.CenterY > firstY && o.B.CenterY < lastY)) return false;
        if (labels[column[0]].B.Untranslated.Any(o => Math.Min(o.X1, union.Right) > Math.Max(o.X0, union.Left) && o.CenterY > firstY && o.CenterY < lastY)) return false;
        bool Across(RectangleF o) => Math.Min(o.Right, union.Right) - Math.Max(o.Left, union.Left) > 0;

        var screen = g.VisibleClipBounds;
        double top = screen.Top - oy, bottom = screen.Bottom - oy;
        var around = labels.Where((_, k) => !column.Contains(k)).Select(BackOf)
            .Concat(labels[column[0]].B.Untranslated.Select(o => RectangleF.FromLTRB((float)o.X0, (float)o.Y0, (float)o.X1, (float)o.Y1)));
        foreach (var o in around.Where(Across))
        {
            if (o.Top + o.Height / 2 >= lastY) bottom = Math.Min(bottom, o.Top - 2);
            else top = Math.Max(top, o.Bottom + 2);
        }
        float sourceTop = (float)labels[column[0]].B.Y0 - 2, sourceBottom = (float)lastY + 2;

        var family = FontRegistry.Get(style.FontFamily);
        var fontStyle = FontRegistry.SafeStyle(family, FontStyle.Regular);
        float padY = 3 + (float)Math.Clamp(style.Outline, 0, 8) / 2;
        float narrow = union.Right, wide = (float)Math.Min(screen.Right - ox - 4, union.Right + 0.35 * union.Width);
        foreach (var (x, y0, y1) in labels.Where((_, k) => !column.Contains(k)).Select(BackOf).Select(o => ((double)o.Left, (double)o.Top, (double)o.Bottom))
                     .Concat(labels[column[0]].B.Untranslated.Select(o => (o.X0, o.Y0, o.Y1))))
            if (x >= narrow - 2 && y1 > union.Top - 4 && y0 < union.Bottom + 4) wide = (float)Math.Min(wide, x - 12);
        wide = Math.Max(narrow, wide);
        foreach (var (stretch, scale, ratio) in new[]
                 {
                     (0f, 1f, 0.85f), (0.5f, 1f, 0.85f), (1f, 1f, 0.85f), (1f, 1f, 0.8f), (1f, 0.95f, 0.85f), (1f, 0.95f, 0.8f), (1f, 0.9f, 0.85f), (1f, 0.85f, 0.85f),
                     (1f, 0.85f, 0.75f), (1f, 0.8f, 0.7f),
                 })
        {
            union = RectangleF.FromLTRB(union.Left, union.Top, narrow + (wide - narrow) * stretch, union.Bottom);
            var texts = new Dictionary<int, Label>();
            var originals = new Dictionary<int, (float Size, SizeF Ms)>();
            float content = 2 * padY, tight = 0, loose = 0;
            foreach (int i in column)
            {
                var l = labels[i];
                float size = l.Size * scale, width = union.Right - l.Rect.Left - 2 * l.PadX + 2;
                using (var font = new Font(family, size, FontRegistry.SafeStyle(family, style.Bold ? FontStyle.Bold : FontStyle.Regular), GraphicsUnit.Pixel))
                using (var format = LabelFormat(l.B.Align, l.Text))
                    l = l with { Size = size, Ms = g.MeasureString(l.Text, font, new SizeF(width, 100000), format) };
                l = l with { Rect = l.Rect with { Width = width + 2 * l.PadX - 2 } };
                texts[i] = l;
                content += l.Ms.Height;
                if (i != column[^1])
                {
                    tight += size * 0.12f;
                    loose += size * 0.4f;
                }
                if (!wanted(l) || Caption(l)) continue;
                float small = Math.Min(size, Math.Max(ratio > 0.7f ? 10.5f : 9.5f, size * ratio));
                using var smallFont = new Font(family, small, fontStyle, GraphicsUnit.Pixel);
                using var smallFormat = LabelFormat(l.B.Align, l.B.Source(style));
                originals[i] = (small, g.MeasureString(l.B.Source(style), smallFont, new SizeF(width, 100000), smallFormat));
                content += originals[i].Ms.Height;
            }
            var together = string.Join("\n", originals.Keys.Select(i => texts[i].B.Source(style)));
            float gap = 0, left = column.Min(i => texts[i].Rect.X + texts[i].PadX), room = union.Right - left - texts[column[0]].PadX + 2;
            if (style.OriginalGrouped && originals.Count > 0)
            {
                float small = originals.Values.Min(o => o.Size);
                using var smallFont = new Font(family, small, fontStyle, GraphicsUnit.Pixel);
                using var smallFormat = LabelFormat(texts[column[0]].B.Align, together);
                var all = g.MeasureString(together, smallFont, new SizeF(room, 100000), smallFormat);
                gap = small * 0.8f;
                content += all.Height + gap - originals.Values.Sum(o => o.Ms.Height);
                originals = new() { [column[^1]] = (small, all) };
            }
            if (content + tight > bottom - top) continue;

            float height = (float)Math.Min(bottom - top, Math.Max(
                Math.Clamp(bottom - Math.Min(union.Top, sourceTop), content + tight, content + loose),
                Math.Max(union.Bottom, sourceBottom) - Math.Min(union.Top, sourceTop)));
            float start = (float)Math.Max(top, Math.Min(Math.Min(union.Top, sourceTop), bottom - height));
            if (start > sourceTop + 2 || start + height < sourceBottom - 2) return false;
            float spread = (height - content) / (column.Count - 1), y = start + padY;
            foreach (int i in column)
            {
                var l = texts[i];
                labels[i] = l with
                {
                    Rect = l.Rect with { Y = y, Height = l.Ms.Height },
                    Back = i == column[0] ? new RectangleF(union.X, start, union.Width, height) : RectangleF.Empty,
                };
                y += l.Ms.Height;
                if (originals.TryGetValue(i, out var o) && style.OriginalGrouped)
                    labels[i] = labels[i] with
                    {
                        Original = together, OriginalSize = o.Size, OriginalAlign = texts[column[0]].B.Align, DividerY = y + gap / 2,
                        OriginalRect = new RectangleF(left, y + gap, room, o.Ms.Height + 2),
                    };
                else if (originals.ContainsKey(i))
                {
                    labels[i] = labels[i] with
                    {
                        Original = l.B.Source(style), OriginalSize = o.Size, OriginalAlign = l.B.Align,
                        OriginalRect = new RectangleF(l.Rect.X + l.PadX, y, l.Rect.Width - 2 * l.PadX + 2, o.Ms.Height + 2),
                    };
                    y += o.Ms.Height;
                }
                y += spread;
            }
            return true;
        }
        return false;
    }

    private static bool Caption(Label l) =>
        l.B.Lines <= 1 && l.B.Text.Length < 50 && (l.B.Text.IndexOfAny(['•', '·']) > 0 || System.Text.RegularExpressions.Regex.IsMatch(l.B.Text, @"\d\s?[a-z]{1,2}\.? ago\s*$"));

    private static bool Neighbours(Label a, Label b) =>
        a.Base / b.Base is >= 0.75f and <= 1.34f && Math.Abs(a.B.X0 - b.B.X0) <= Math.Max(4, 0.6 * a.B.LineHeight);

    private static Placement? Place(Graphics g, List<Label> labels, List<int> members, int ox, int oy, OverlayStyle style, out int blocker) =>
        PlaceAt(g, labels, members, ox, oy, style, 0.75f, out blocker) ?? PlaceAt(g, labels, members, ox, oy, style, 0.7f, out blocker);

    private static Placement? PlaceAt(Graphics g, List<Label> labels, List<int> members, int ox, int oy, OverlayStyle style, float ratio, out int blocker)
    {
        blocker = -1;
        var last = labels[members[^1]];
        var main = members.Select(i => labels[i]).MaxBy(l => l.B.Width * l.B.Height)!;
        var union = members.Select(i => labels[i].Rect).Aggregate(RectangleF.Union);
        double slack = 0.3 * main.B.LineHeight;
        if (members.Count > 1 && labels.Where((_, k) => !members.Contains(k)).Any(o => BackOf(o).IntersectsWith(union) &&
                o.B.CenterY > labels[members[0]].B.CenterY - slack && o.B.CenterY < last.B.CenterY + slack)) return null;
        float padY = 3 + (float)Math.Clamp(style.Outline, 0, 8) / 2;
        float size = Math.Min(main.Size, Math.Max(10, main.Size * ratio)), gap = main.Size * 0.1f;
        var text = string.Join("\n", members.Select(i => labels[i].B.Source(style)));
        var family = FontRegistry.Get(style.FontFamily);
        SizeF ms;
        using (var font = new Font(family, size, FontRegistry.SafeStyle(family, FontStyle.Regular), GraphicsUnit.Pixel))
        using (var format = LabelFormat(main.B.Align, text))
            ms = g.MeasureString(text, font, new SizeF(union.Width - 2 * main.PadX + 2, 100000), format);

        float need = members.Count == 1
            ? last.Ms.Height + gap + ms.Height + 2 * padY - union.Height
            : last.Rect.Y + (last.Rect.Height + last.Ms.Height) / 2 + gap + ms.Height + padY - union.Bottom;
        float add = Math.Max(0, need);

        var screen = g.VisibleClipBounds;
        double top = screen.Top - oy, bottom = screen.Bottom - oy;
        foreach (var o in last.B.Untranslated)
        {
            if (Math.Min(o.X1, union.Right) - Math.Max(o.X0, union.Left) <= 0) continue;
            if (o.CenterY >= union.Bottom) bottom = Math.Min(bottom, o.Y0);
            else if (o.CenterY <= union.Top) top = Math.Max(top, o.Y1);
        }
        int above = -1, below = -1;
        for (int k = 0; k < labels.Count; k++)
        {
            if (members.Contains(k)) continue;
            var o = BackOf(labels[k]);
            if (Math.Min(o.Right, union.Right) - Math.Max(o.Left, union.Left) <= 0) continue;
            if (o.Top + o.Height / 2 > union.Top + union.Height / 2)
            {
                if (below < 0 || o.Top < BackOf(labels[below]).Top) below = k;
                bottom = Math.Min(bottom, o.Top);
            }
            else
            {
                if (above < 0 || o.Bottom > BackOf(labels[above]).Bottom) above = k;
                top = Math.Max(top, o.Bottom);
            }
        }
        float down = (float)Math.Clamp(bottom - 2 - union.Bottom, 0, add), up = add - down;
        if (up <= 0 || union.Top - up >= top + 2)
            return new Placement(members, new RectangleF(union.X, union.Y - up, union.Width, union.Height + add), up, text, size, ms, gap, main.B.Align);

        var candidates = new List<(int Index, double Gap, bool Similar)>();
        foreach (int k in new[] { above, below })
        {
            if (k < 0) continue;
            var o = BackOf(labels[k]);
            double distance = k == above ? union.Top - o.Bottom : o.Top - union.Bottom;
            float shared = Math.Min(o.Right, union.Right) - Math.Max(o.Left, union.Left);
            if (distance > 1.5 * main.B.LineHeight || shared < 0.5f * Math.Min(o.Width, union.Width)) continue;
            candidates.Add((k, distance, labels[k].Base / main.Base is >= 0.75f and <= 1.34f));
        }
        if (candidates.Count > 0) blocker = candidates.OrderByDescending(c => c.Similar).ThenBy(c => c.Gap).First().Index;
        return null;
    }

    private static void Apply(List<Label> labels, Placement p)
    {
        foreach (int i in p.Members)
        {
            var l = labels[i];
            labels[i] = l with { Rect = l.Rect with { Y = l.Rect.Y - p.Up }, Back = i == p.Members[0] ? p.Back : RectangleF.Empty };
        }
        int at = p.Members[^1];
        var last = labels[at];
        if (p.Members.Count == 1)
        {
            float y = p.Back.Y + (p.Back.Height - last.Ms.Height - p.Gap - p.Ms.Height) / 2;
            last = last with { Rect = last.Rect with { Y = y, Height = last.Ms.Height } };
        }
        float textBottom = last.Rect.Y + (last.Rect.Height + last.Ms.Height) / 2;
        labels[at] = last with
        {
            Original = p.Text, OriginalSize = p.Size, OriginalAlign = p.Align,
            OriginalRect = new RectangleF(p.Back.X + last.PadX, textBottom + p.Gap, p.Back.Width - 2 * last.PadX + 2, p.Ms.Height + 2),
        };
    }

    private static StringFormat LabelFormat(TextAlign align, string text, bool paragraph = false)
    {
        var format = new StringFormat(StringFormat.GenericTypographic) { Trimming = StringTrimming.None };
        format.FormatFlags &= ~StringFormatFlags.NoWrap;
        bool rtl = TextLayout.IsRightToLeft(text);
        if (rtl) format.FormatFlags |= StringFormatFlags.DirectionRightToLeft;
        format.Alignment = align == TextAlign.Center ? StringAlignment.Center
            : rtl ? (paragraph || align == TextAlign.Right ? StringAlignment.Near : StringAlignment.Far)
            : align == TextAlign.Right ? StringAlignment.Far : StringAlignment.Near;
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
        using var format = LabelFormat(b.Align, text);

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
        var family = FontRegistry.Get(st.FontFamily);
        var style = FontRegistry.SafeStyle(family, st.Bold ? FontStyle.Bold : FontStyle.Regular);
        using var format = LabelFormat(b.Align, l.Text, paragraph: b.Lines > 1);
        using var font = new Font(family, size, style, GraphicsUnit.Pixel);

        var back = OverlayStyle.ParseColor(st.BackColor, Color.FromArgb(0x1C, 0x1C, 0x1F));
        int alpha = (int)Math.Clamp(st.BackOpacity * 255, 0, 255);
        if (l.Back != null && st.BackOpacity >= 0.5) alpha = Math.Max(alpha, 247);
        bool native = st.MatchColors && b.SampledBack is not null;
        if (native)
        {
            back = b.SampledBack!.Value;
            alpha = 255;
        }
        bool darkBack = back.GetBrightness() < 0.5f;
        var plate = BackOf(l) with { X = BackOf(l).X + ox, Y = BackOf(l).Y + oy };
        if (alpha > 2 && paintBack && plate.Width > 0)
        {
            float radius = (float)Math.Clamp(st.CornerRadius, 0, Math.Min(plate.Width, plate.Height) / 2);
            using var path = RoundedRect(plate, radius);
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
        DrawText(g, l.Text, font, new RectangleF(x + padX, y + (h - ms.Height) / 2, w - 2 * padX + 2, ms.Height + 2), format, fore, outline, st);
        if (l.Original == null) return;
        using var originalFont = new Font(family, l.OriginalSize, FontRegistry.SafeStyle(family, FontStyle.Regular), GraphicsUnit.Pixel);
        var dim = outline > 0 || alpha < 128 ? Blend(fore, OverlayStyle.ParseColor(st.OutlineColor, Color.Black), 0.2f) : Blend(fore, back, 0.18f);
        using var originalFormat = LabelFormat(l.OriginalAlign, l.Original, paragraph: b.Lines > 1);
        if (l.DividerY > 0)
        {
            using var line = new Pen(Color.FromArgb(90, dim), 1);
            g.DrawLine(line, l.OriginalRect.X + ox, l.DividerY + oy, l.OriginalRect.Right - 2 + ox, l.DividerY + oy);
        }
        DrawText(g, l.Original, originalFont, l.OriginalRect with { X = l.OriginalRect.X + ox, Y = l.OriginalRect.Y + oy },
            originalFormat, dim, outline * 0.7f, st);
    }

    private static Color Blend(Color a, Color b, float t) => Color.FromArgb(255,
        (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));

    private static void DrawText(Graphics g, string text, Font font, RectangleF textRect, StringFormat format, Color fore, float outline, OverlayStyle st)
    {
        float size = font.Size;
        int style = (int)font.Style;
        float shadowOffset = Math.Max(1f, size * 0.06f);

        if (outline > 0 || st.Shadow)
        {
            using var path = new GraphicsPath();
            path.AddString(text, font.FontFamily, style, size, textRect, format);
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
