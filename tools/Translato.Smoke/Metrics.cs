using System.Collections;
using System.Drawing;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Translato.Core;
using Translato.Native;

namespace Translato.Smoke;

public sealed record LabelInfo(TextBlock B, string Text, float Base, float Size, SizeF Ms, float PadX, RectangleF Rect);

public sealed record BlockMetric(
    string Text, string Translation, int Lines, double TruthPx, double OcrFont, float Base, float Size,
    double EstRatio, double FitRatio, double Ratio, float[] Rect, float[] Orig,
    bool Truncated, bool WordBroken, bool Outside, double Peek, string? Hides);

public sealed record SceneMetric(
    string Scene, string Source, string Target, int Truth, int OcrBlocks, int Blocks, int Missed,
    double MinRatio, double MedianRatio, int Small, int Tiny, int Overlaps, int Truncated, int WordBroken,
    int Outside, int Peeks, int Hides, int BackOverlaps, List<string> Overlap, List<BlockMetric> Items);

public static class Metrics
{
    private const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Static;
    private static readonly MethodInfo FitM = typeof(OverlayWindow).GetMethod("Fit", Priv)!;
    private static readonly MethodInfo HarmonizeM = typeof(OverlayWindow).GetMethod("Harmonize", Priv)!;
    private static readonly MethodInfo SeparateM = typeof(OverlayWindow).GetMethod("Separate", Priv)!;
    private static readonly MethodInfo SeparateXM = typeof(OverlayWindow).GetMethod("SeparateX", Priv)!;
    private static readonly MethodInfo FormatM = typeof(OverlayWindow).GetMethod("LabelFormat", Priv)!;
    private static readonly Type LabelT = typeof(OverlayWindow).GetNestedType("Label", BindingFlags.NonPublic)!;

    private static T Get<T>(object o, string name) => (T)LabelT.GetProperty(name)!.GetValue(o)!;

    public static List<LabelInfo> Layout(Graphics g, IReadOnlyList<TextBlock> blocks, OverlayStyle style)
    {
        var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(LabelT))!;
        foreach (var b in blocks)
            list.Add(FitM.Invoke(null, [g, b, style, null, null, null, null]));
        HarmonizeM.Invoke(null, [g, list, style]);
        SeparateXM.Invoke(null, [g, list, style]);
        SeparateM.Invoke(null, [g, list, style]);
        var res = new List<LabelInfo>();
        foreach (var l in list)
            res.Add(new LabelInfo(Get<TextBlock>(l, "B"), Get<string>(l, "Text"), Get<float>(l, "Base"), Get<float>(l, "Size"),
                Get<SizeF>(l, "Ms"), Get<float>(l, "PadX"), Get<RectangleF>(l, "Rect")));
        return res;
    }

    private static double Median(IEnumerable<double> v)
    {
        var s = v.OrderBy(x => x).ToList();
        if (s.Count == 0) return 0;
        return s.Count % 2 == 1 ? s[s.Count / 2] : (s[s.Count / 2 - 1] + s[s.Count / 2]) / 2;
    }

    private static double Area(RectangleF r) => Math.Max(0, r.Width) * Math.Max(0, r.Height);

    private static RectangleF Box(TextBlock b) => new((float)b.X0, (float)b.Y0, (float)b.Width, (float)b.Height);

    private static double TruthFor(TextBlock b, IReadOnlyList<TruthText> truth)
    {
        var box = RectangleF.Inflate(Box(b), 3, 3);
        var inside = truth.Where(t => box.Contains(t.Rect.X + t.Rect.Width / 2, t.Rect.Y + t.Rect.Height / 2)).Select(t => (double)t.Px).ToList();
        if (inside.Count > 0) return Median(inside);
        var best = truth.Select(t => (t, a: Area(RectangleF.Intersect(t.Rect, Box(b))))).Where(x => x.a > 0).OrderByDescending(x => x.a).FirstOrDefault();
        return best.t?.Px ?? 0;
    }

    public static SceneMetric Compute(Graphics g, string scene, string source, string target, IReadOnlyList<TextBlock> all,
        IReadOnlyList<TextBlock> blocks, IReadOnlyList<TruthText> truth, int areaW, int areaH, OverlayStyle style, List<LabelInfo> labels)
    {
        var family = FontRegistry.Get(style.FontFamily);
        var fstyle = FontRegistry.SafeStyle(family, style.Bold ? FontStyle.Bold : FontStyle.Regular);
        var items = new List<BlockMetric>();
        var untranslated = all.Where(o => !blocks.Contains(o)).ToList();
        foreach (var l in labels)
        {
            var b = l.B;
            double truthPx = TruthFor(b, truth);
            using var format = (StringFormat)FormatM.Invoke(null, [b.Align, l.Text, b.Lines > 1])!;
            using var font = new Font(family, l.Size, fstyle, GraphicsUnit.Pixel);
            float tw = l.Rect.Width - 2 * l.PadX + 2;
            g.MeasureString(l.Text, font, new SizeF(tw, l.Ms.Height + 2), format, out int chars, out _);
            bool truncated = chars < l.Text.Length;
            bool broken = l.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Any(w => w.Length > 1 && !w.Any(c => c > 0x2E80) && g.MeasureString(w, font, 100000, format).Width > tw + 0.5f);
            bool outside = l.Rect.Left < -0.5f || l.Rect.Top < -0.5f || l.Rect.Right > areaW + 0.5f || l.Rect.Bottom > areaH + 0.5f;
            var orig = Box(b);
            double peek = Area(orig) > 0 ? 1 - Area(RectangleF.Intersect(orig, l.Rect)) / Area(orig) : 0;
            var hides = untranslated.Where(o => Area(RectangleF.Intersect(Box(o), l.Rect)) > 0.3 * Area(Box(o))).Select(o => o.Text).ToList();
            items.Add(new BlockMetric(b.Text, l.Text, b.Lines, Math.Round(truthPx, 1), Math.Round(b.FontHeight, 1), (float)Math.Round(l.Base, 1), (float)Math.Round(l.Size, 1),
                truthPx > 0 ? Math.Round(l.Base / truthPx, 2) : 0, Math.Round(l.Size / Math.Max(1, l.Base), 2), truthPx > 0 ? Math.Round(l.Size / truthPx, 2) : 0,
                [(float)Math.Round(l.Rect.X), (float)Math.Round(l.Rect.Y), (float)Math.Round(l.Rect.Width), (float)Math.Round(l.Rect.Height)],
                [(float)Math.Round(orig.X), (float)Math.Round(orig.Y), (float)Math.Round(orig.Width), (float)Math.Round(orig.Height)],
                truncated, broken, outside, Math.Round(peek, 2), hides.Count > 0 ? string.Join(" | ", hides) : null));
        }
        var overlaps = new List<string>();
        int back = 0;
        for (int i = 0; i < labels.Count; i++)
            for (int j = i + 1; j < labels.Count; j++)
            {
                var r = RectangleF.Intersect(labels[i].Rect, labels[j].Rect);
                if (r.Width > 2 && r.Height > 2) back++;
                var k = RectangleF.Intersect(Ink(labels[i]), Ink(labels[j]));
                if (k.Width > 1 && k.Height > 1) overlaps.Add($"{Short(labels[i].B.Text)} <> {Short(labels[j].B.Text)} ({k.Width:0}x{k.Height:0})");
            }
        int missed = truth.Count(t => !all.Any(o => RectangleF.Inflate(Box(o), 4, 4).Contains(t.Rect.X + t.Rect.Width / 2, t.Rect.Y + t.Rect.Height / 2)));
        var ratios = items.Where(x => x.Ratio > 0).Select(x => x.Ratio).ToList();
        return new SceneMetric(scene, source, target, truth.Count, all.Count, blocks.Count, missed,
            ratios.Count > 0 ? ratios.Min() : 0, Math.Round(Median(ratios), 2),
            ratios.Count(r => r < 0.75), ratios.Count(r => r < 0.6), overlaps.Count,
            items.Count(x => x.Truncated), items.Count(x => x.WordBroken), items.Count(x => x.Outside),
            items.Count(x => x.Peek > 0.2), items.Count(x => x.Hides != null), back, overlaps, items);
    }

    private static RectangleF Ink(LabelInfo l)
    {
        float top = l.Rect.Y + (l.Rect.Height - l.Ms.Height) / 2 + 0.28f * l.Size;
        float bottom = l.Rect.Y + (l.Rect.Height + l.Ms.Height) / 2 - 0.03f * l.Size;
        float w = Math.Min(l.Ms.Width, l.Rect.Width - 2 * l.PadX);
        float x = l.B.Align switch
        {
            TextAlign.Right => l.Rect.Right - l.PadX - w,
            TextAlign.Center => l.Rect.X + (l.Rect.Width - w) / 2,
            _ => l.Rect.X + l.PadX,
        };
        return new RectangleF(x, top, w, bottom - top);
    }

    private static string Short(string s) => s.Length > 24 ? s[..24] + "…" : s;

    private static readonly JsonSerializerOptions Json = new()
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static void Append(string file, SceneMetric m) => File.AppendAllText(file, JsonSerializer.Serialize(m, Json) + "\n", Encoding.UTF8);

    public static string Header => "scene\tsrc\ttgt\ttruth\tocr\tblocks\tmissed\tminR\tmedR\tsmall\ttiny\tinkOverlap\tbackOverlap\ttrunc\tbroken\toutside\tpeek\thides";

    public static string Row(SceneMetric m) => string.Join('\t', m.Scene, m.Source, m.Target, m.Truth, m.OcrBlocks, m.Blocks, m.Missed,
        m.MinRatio.ToString("0.00", CultureInfo.InvariantCulture), m.MedianRatio.ToString("0.00", CultureInfo.InvariantCulture),
        m.Small, m.Tiny, m.Overlaps, m.BackOverlaps, m.Truncated, m.WordBroken, m.Outside, m.Peeks, m.Hides);

    public static int Report(string root)
    {
        var all = Directory.GetFiles(root, "metrics.jsonl", SearchOption.AllDirectories)
            .SelectMany(f => File.ReadAllLines(f).Where(l => l.Length > 0).Select(l => JsonSerializer.Deserialize<SceneMetric>(l, Json)!)).ToList();
        Console.WriteLine(Header);
        foreach (var m in all.OrderBy(m => m.Scene).ThenBy(m => m.Target)) Console.WriteLine(Row(m));
        Console.WriteLine();
        Console.WriteLine("target\truns\tblocks\tmedR\tsmall\ttiny\tinkOverlap\tbackOverlap\ttrunc\tbroken\toutside\tpeek\thides");
        foreach (var grp in all.GroupBy(m => m.Target).OrderBy(x => x.Key))
        {
            var r = grp.SelectMany(m => m.Items).Where(x => x.Ratio > 0).Select(x => x.Ratio).ToList();
            Console.WriteLine(string.Join('\t', grp.Key, grp.Count(), grp.Sum(m => m.Blocks), Median(r).ToString("0.00", CultureInfo.InvariantCulture),
                grp.Sum(m => m.Small), grp.Sum(m => m.Tiny), grp.Sum(m => m.Overlaps), grp.Sum(m => m.BackOverlaps), grp.Sum(m => m.Truncated), grp.Sum(m => m.WordBroken),
                grp.Sum(m => m.Outside), grp.Sum(m => m.Peeks), grp.Sum(m => m.Hides)));
        }
        var tot = all.SelectMany(m => m.Items).ToList();
        Console.WriteLine($"TOTAL runs={all.Count} blocks={tot.Count} small={tot.Count(x => x.Ratio is > 0 and < 0.75)} tiny={tot.Count(x => x.Ratio is > 0 and < 0.6)} " +
            $"inkOverlaps={all.Sum(m => m.Overlaps)} backOverlaps={all.Sum(m => m.BackOverlaps)} trunc={tot.Count(x => x.Truncated)} broken={tot.Count(x => x.WordBroken)} outside={tot.Count(x => x.Outside)} " +
            $"peek={tot.Count(x => x.Peek > 0.2)} hides={tot.Count(x => x.Hides != null)} estLow={tot.Count(x => x.EstRatio is > 0 and < 0.8)} fitLow={tot.Count(x => x.FitRatio < 0.75)}");
        return 0;
    }
}
