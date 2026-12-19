using System.Diagnostics;
using System.Drawing;
using Translato.Core;
using Translato.Native;
using Translato.Ocr;
using Translato.Smoke;
using Translato.Translation;

Loc.Apply("system");
if (args.Length == 2 && args[0] == "--read")
{
    Console.OutputEncoding = System.Text.Encoding.UTF8;
    int good = 0, total = 0, read = 0;
    static string Bare(string s) => s.Replace(" ", "").ToLowerInvariant();
    foreach (var line in File.ReadAllLines(args[1]).Where(l => l.Contains('|')))
    {
        var p = line.Split('|');
        var got = Romaji.Of(p[0], "ja");
        total++;
        if (Bare(got) == Bare(p[1])) read++;
        if (got == p[1]) good++;
        else Console.WriteLine($"{p[0]}\n   надо  {p[1]}\n   вышло {got}");
    }
    Console.WriteLine($"Прочитано верно {read} из {total}, полностью совпало {good}");
    return;
}
if (args.Contains("--selftest")) Environment.Exit(SelfTest.Run());

if (Array.IndexOf(args, "--preview") is var pv and >= 0)
{
    var dir = args.Length > pv + 1 ? args[pv + 1] : "preview";
    int pw = args.Length > pv + 3 && int.TryParse(args[pv + 2], out var wArg) ? wArg : 600, ph = args.Length > pv + 3 && int.TryParse(args[pv + 3], out var hArg) ? hArg : 250;
    Directory.CreateDirectory(dir);
    var styles = OverlayStyle.Presets.Select(p => (p.Key, p.Style)).ToList();
    styles.Add(("custom-big", new OverlayStyle { FontScale = 1.5, Outline = 3, Bold = true, CornerRadius = 16 }));
    styles.Add(("custom-sharp", new OverlayStyle { CornerRadius = 0, BackOpacity = 1 }));
    foreach (var (key, st) in styles.ToList())
    {
        var both = st.Clone();
        both.ShowOriginal = true;
        styles.Add((key + "-original", both));
    }
    foreach (var (key, st) in styles)
    {
        foreach (var scene in new[] { OverlayWindow.RdrScene, OverlayWindow.LisScene })
        {
            using var bmp = OverlayWindow.RenderPreview(st, pw, ph, scene, Loc.TFor("ru", scene.SampleKey));
            bmp.Save(Path.Combine(dir, key.Replace("style.preset.", "") + "-" + Path.GetFileNameWithoutExtension(scene.Asset) + ".png"));
        }
    }
    foreach (var scene in new[] { OverlayWindow.RdrScene, OverlayWindow.LisScene })
        using (var orig = OverlayWindow.RenderPreview(new OverlayStyle(), pw, ph, scene, null))
            orig.Save(Path.Combine(dir, "original-" + Path.GetFileNameWithoutExtension(scene.Asset) + ".png"));
    foreach (var lang in Loc.Available.Select(l => l.Code))
        foreach (var scene in new[] { OverlayWindow.RdrScene, OverlayWindow.LisScene })
        {
            using var bmp = OverlayWindow.RenderPreview(new OverlayStyle(), pw, ph, scene, Loc.TFor(lang, scene.SampleKey));
            bmp.Save(Path.Combine(dir, "lang-" + lang + "-" + Path.GetFileNameWithoutExtension(scene.Asset) + ".png"));
        }
    Console.WriteLine($"Сохранено в {Path.GetFullPath(dir)}");
    return;
}

if (args.Contains("--ink"))
{
    foreach (var fam in new[] { "Segoe UI", "Arial", "Georgia", "Yu Gothic UI", "Microsoft YaHei UI", "Malgun Gothic" })
        foreach (var s in new[] { "Kaze dungeon", "[12:01] Kaze", "Melee", "Name", "MISSION", "Notes", "accuracy", "ねえ、さっき", "装备详情", "길드 하늘", "Инвентарь" })
        {
            using var path = new System.Drawing.Drawing2D.GraphicsPath();
            using var ff = new FontFamily(fam);
            path.AddString(s, ff, 0, 100, new PointF(0, 0), StringFormat.GenericTypographic);
            var r = path.GetBounds();
            Console.WriteLine($"{fam}\t{s}\tink={r.Height:0}\test={TextLayout.EstimateFontHeight(s, r.Height):0}");
        }
    return;
}

if (Array.IndexOf(args, "--report") is var rp and >= 0) Environment.Exit(Metrics.Report(args.Length > rp + 1 ? args[rp + 1] : "."));

var translator = new TranslationService();
var ocr = new ScreenOcr();
if (args.Contains("--windows-ocr")) SettingsStore.Current.OcrEngine = "windows";
args = args.Where(a => a != "--windows-ocr").ToArray();
var enhance = !args.Contains("--plain");
var fake = args.Contains("--fake");
var deepl = args.Contains("--deepl");
args = args.Where(a => a != "--fake" && a != "--plain" && a != "--deepl").ToArray();
var autoLang = args.Contains("--auto");
args = args.Where(a => a != "--auto").ToArray();
string? Option(string name)
{
    var i = Array.IndexOf(args, name);
    if (i < 0 || i + 1 >= args.Length) return null;
    var v = args[i + 1];
    args = args.Where((_, k) => k != i && k != i + 1).ToArray();
    return v;
}
var style = new OverlayStyle();
if (Option("--preset") is { } preset) style = OverlayStyle.Presets.First(p => p.Key.EndsWith(preset)).Style;
var areaText = Option("--area");
style.OriginalGrouped = args.Contains("--grouped");
style.ShowOriginal = style.OriginalGrouped || args.Contains("--original");
style.ShowRomaji = args.Contains("--romaji");
args = args.Where(a => a is not ("--original" or "--grouped" or "--romaji")).ToArray();
var targets = (Option("--to") ?? "ru").Split(',', StringSplitOptions.RemoveEmptyEntries);
var budget = int.TryParse(Option("--budget"), out var bud) ? bud : 30000;
var cachePath = Option("--cache");
Real? real = null;

if (args.Length > 0 && args[0] == "--suite")
{
    var dir = args.Length > 1 ? args[1] : "smoke";
    Directory.CreateDirectory(dir);
    if (deepl) real = new Real(cachePath ?? Path.Combine(dir, "deepl-cache.json"), budget);
    var only = args.Length > 2 ? args[2].Split(',') : null;
    var tsv = new List<string> { Metrics.Header };
    foreach (var t in targets)
    {
        var sub = targets.Length > 1 ? Path.Combine(dir, t) : dir;
        Directory.CreateDirectory(sub);
        var mf = Path.Combine(sub, "metrics.jsonl");
        if (File.Exists(mf)) File.Delete(mf);
    }
    foreach (var scene in Scenes.All)
    {
        if (only != null && !only.Any(o => scene.Name.Contains(o))) continue;
        using var image = scene.Draw();
        var truth = Scenes.Truth.ToList();
        var source = autoLang ? Languages.AutoCode : scene.Source;
        var sw = Stopwatch.StartNew();
        var all = await ocr.RecognizeAsync(image, source, new OcrOptions(true, enhance));
        Console.WriteLine($"=== {scene.Name} OCR {all.Count} блоков за {sw.Elapsed.TotalSeconds:0.0} с ({ocr.LastInfo})");
        foreach (var target in targets)
        {
            if (Languages.Primary(target) == Languages.Primary(scene.Source)) continue;
            var sub = targets.Length > 1 ? Path.Combine(dir, target) : dir;
            var copies = all.Select(Clone).ToList();
            var (result, metric) = await Process(image, copies, source, target, scene.Name, truth);
            using (result)
            {
                using var pair = new Bitmap(image.Width * 2 + 20, image.Height);
                using (var g = Graphics.FromImage(pair))
                {
                    g.Clear(Color.FromArgb(60, 60, 60));
                    g.DrawImage(image, 0, 0);
                    g.DrawImage(result, image.Width + 20, 0);
                }
                pair.Save(Path.Combine(sub, scene.Name + ".png"));
            }
            Metrics.Append(Path.Combine(sub, "metrics.jsonl"), metric);
            tsv.Add(Metrics.Row(metric));
        }
    }
    File.WriteAllLines(Path.Combine(dir, "summary.tsv"), tsv);
    foreach (var line in tsv) Console.WriteLine(line);
    if (real != null) Console.WriteLine($"DeepL: потрачено {real.Spent} символов");
    Console.WriteLine($"Сохранено в {Path.GetFullPath(dir)}");
    return;
}

var input = args.Length > 0 && args[0].Length > 0 ? args[0] : null;
var output = args.Length > 1 ? args[1] : "smoke-result.png";
var src = args.Length > 2 ? args[2] : "en";
var tgt = args.Length > 3 ? args[3] : "ru";
if (deepl) real = new Real(cachePath ?? "deepl-cache.json", budget);
var repeat = int.TryParse(Environment.GetEnvironmentVariable("TRANSLATO_REPEAT"), out var rep) ? Math.Max(1, rep) : 1;
if (areaText != null && input != null)
{
    var v = areaText.Split(',').Select(int.Parse).ToArray();
    using var full = new Bitmap(input);
    using var part = full.Clone(new Rectangle(v[0], v[1], v[2], v[3]), System.Drawing.Imaging.PixelFormat.Format32bppArgb);
    var all = await ocr.RecognizeAsync(part, src, new OcrOptions(true, enhance));
    var blocks = TextLayout.ToTranslate(all, src, tgt);
    var texts = blocks.Select(b => b.Text).ToList();
    var outcome = real != null ? await real.TranslateAsync(texts, src, tgt)
        : new TranslationOutcome { Texts = texts.Select(t => Fake.Translate(t, src, tgt)).ToArray(), Failed = new bool[blocks.Count] };
    for (int i = 0; i < blocks.Count; i++) blocks[i].Translation = outcome.Texts[i];
    TextLayout.Arrange(blocks, all, v[2], v[3], new RectangleF(-v[0], -v[1], full.Width, full.Height));
    using (var g = Graphics.FromImage(full))
    {
        OverlayWindow.RenderLabels(g, blocks, v[0], v[1], style);
        g.DrawRectangle(Pens.Red, v[0], v[1], v[2], v[3]);
    }
    full.Save(output);
    return;
}
using (var image = input != null ? new Bitmap(input) : Scenes.All[0].Draw())
    for (int r = 0; r < repeat; r++)
    {
        var truth = input == null ? Scenes.Truth.ToList() : [];
        var all = await ocr.RecognizeAsync(image, src, new OcrOptions(true, enhance));
        var (result, _) = await Process(image, all, src, tgt, "single", truth);
        using (result) result.Save(output);
    }
Console.WriteLine($"Сохранено: {Path.GetFullPath(output)}");

static TextBlock Clone(TextBlock b) => new()
{
    Text = b.Text, X0 = b.X0, Y0 = b.Y0, X1 = b.X1, Y1 = b.Y1, LineHeight = b.LineHeight, Lines = b.Lines,
    FontHeight = b.FontHeight, Align = b.Align, RoomRight = b.RoomRight, RoomLeft = b.RoomLeft, RoomDown = b.RoomDown,
    SampledBack = b.SampledBack, SampledFore = b.SampledFore,
};

async Task<(Bitmap, SceneMetric)> Process(Bitmap image, List<TextBlock> all, string source, string target, string name, List<TruthText> truth)
{
    var sw = Stopwatch.StartNew();
    var blocks = TextLayout.ToTranslate(all, source, target);
    if (Languages.IsAuto(source))
        source = LanguageDetector.Detect(string.Join("\n", blocks.Select(b => b.Text))) ?? ocr.DetectedLanguage;
    var texts = blocks.Select(b => b.Text).ToList();
    var outcome = fake
        ? new TranslationOutcome { Texts = texts.Select(t => Fake.Translate(t, source, target)).ToArray(), Failed = new bool[blocks.Count], ProviderName = "fake" }
        : real != null ? await real.TranslateAsync(texts, source, target)
        : await translator.TranslateAsync(texts, source, target, CancellationToken.None);
    TextLayout.Arrange(blocks, all, image.Width, image.Height);
    for (int i = 0; i < blocks.Count; i++)
    {
        blocks[i].Translation = outcome.Texts[i];
        blocks[i].Failed = outcome.Failed[i];
    }
    if (outcome.Error != null) Console.WriteLine("  ! " + outcome.Error);

    var copy = new Bitmap(image);
    SceneMetric metric;
    using (var g = Graphics.FromImage(copy))
    {
        var labels = Metrics.Layout(g, blocks, style);
        metric = Metrics.Compute(g, name, source, target, all, blocks, truth, image.Width, image.Height, style, labels);
        OverlayWindow.RenderLabels(g, blocks, 0, 0, style);
    }
    foreach (var m in metric.Items)
        Console.WriteLine($"  [{target}] {m.Orig[0]},{m.Orig[1]} {m.Orig[2]}x{m.Orig[3]} L{m.Lines} truth={m.TruthPx} base={m.Base} size={m.Size} r={m.Ratio}" +
            $"{(m.Truncated ? " TRUNC" : "")}{(m.WordBroken ? " BROKEN" : "")}{(m.Outside ? " OUT" : "")}{(m.Peek > 0.2 ? $" PEEK{m.Peek}" : "")}{(m.Hides != null ? " HIDES[" + m.Hides + "]" : "")} {m.Text} → {m.Translation}");
    foreach (var o in metric.Overlap) Console.WriteLine($"  [{target}] OVERLAP {o}");
    Console.WriteLine($"  [{target}] {sw.Elapsed.TotalSeconds:0.00} с");
    return (copy, metric);
}
