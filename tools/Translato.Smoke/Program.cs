using System.Diagnostics;
using System.Drawing;
using Translato.Core;
using Translato.Native;
using Translato.Ocr;
using Translato.Smoke;
using Translato.Translation;

Loc.Apply("system");
if (args.Contains("--selftest")) Environment.Exit(SelfTest.Run());

if (Array.IndexOf(args, "--preview") is var pv and >= 0)
{
    var dir = args.Length > pv + 1 ? args[pv + 1] : "preview";
    int pw = args.Length > pv + 3 && int.TryParse(args[pv + 2], out var wArg) ? wArg : 600, ph = args.Length > pv + 3 && int.TryParse(args[pv + 3], out var hArg) ? hArg : 250;
    Directory.CreateDirectory(dir);
    var styles = OverlayStyle.Presets.Select(p => (p.Key, p.Style)).ToList();
    styles.Add(("custom-big", new OverlayStyle { FontScale = 1.5, Outline = 3, Bold = true, CornerRadius = 16 }));
    styles.Add(("custom-sharp", new OverlayStyle { CornerRadius = 0, BackOpacity = 1 }));
    foreach (var (key, st) in styles)
    {
        using var bmp = OverlayWindow.RenderPreview(st, pw, ph, "Wait… did you hear that? I think someone is following us.",
            "Подожди… ты это слышал? Кажется, за нами кто-то идёт.");
        bmp.Save(Path.Combine(dir, key.Replace("style.preset.", "") + ".png"));
    }
    using (var orig = OverlayWindow.RenderPreview(new OverlayStyle(), pw, ph, "Wait… did you hear that? I think someone is following us.", null))
        orig.Save(Path.Combine(dir, "original.png"));
    Console.WriteLine($"Сохранено в {Path.GetFullPath(dir)}");
    return;
}

var translator = new TranslationService();
var ocr = new ScreenOcr();
if (args.Contains("--windows-ocr")) SettingsStore.Current.OcrEngine = "windows";
args = args.Where(a => a != "--windows-ocr").ToArray();
var enhance = !args.Contains("--plain");
var fake = args.Contains("--fake");
args = args.Where(a => a != "--fake").ToArray();
args = args.Where(a => a != "--plain").ToArray();
var autoLang = args.Contains("--auto");
args = args.Where(a => a != "--auto").ToArray();
var style = new OverlayStyle();
var pi = Array.IndexOf(args, "--preset");
if (pi >= 0 && pi + 1 < args.Length)
{
    style = OverlayStyle.Presets.First(p => p.Key.EndsWith(args[pi + 1])).Style;
    args = args.Where((_, i) => i != pi && i != pi + 1).ToArray();
}

if (args.Length > 0 && args[0] == "--suite")
{
    var dir = args.Length > 1 ? args[1] : "smoke";
    Directory.CreateDirectory(dir);
    var only = args.Length > 2 ? args[2] : null;
    foreach (var (name, draw) in Scenes.All)
    {
        if (only != null && !name.Contains(only)) continue;
        using var scene = draw();
        Console.WriteLine($"=== {name}");
        using var result = await Process(scene, autoLang ? Languages.AutoCode : "en", "ru");
        using var pair = new Bitmap(scene.Width * 2 + 20, scene.Height);
        using (var g = Graphics.FromImage(pair))
        {
            g.Clear(Color.FromArgb(60, 60, 60));
            g.DrawImage(scene, 0, 0);
            g.DrawImage(result, scene.Width + 20, 0);
        }
        pair.Save(Path.Combine(dir, name + ".png"));
    }
    Console.WriteLine($"Сохранено в {Path.GetFullPath(dir)}");
    return;
}

var input = args.Length > 0 && args[0].Length > 0 ? args[0] : null;
var output = args.Length > 1 ? args[1] : "smoke-result.png";
var src = args.Length > 2 ? args[2] : "en";
var tgt = args.Length > 3 ? args[3] : "ru";
var repeat = int.TryParse(Environment.GetEnvironmentVariable("TRANSLATO_REPEAT"), out var rep) ? Math.Max(1, rep) : 1;
using (var image = input != null ? new Bitmap(input) : Scenes.All[0].Draw())
    for (int r = 0; r < repeat; r++)
        using (var result = await Process(image, src, tgt))
            result.Save(output);
Console.WriteLine($"Сохранено: {Path.GetFullPath(output)}");

async Task<Bitmap> Process(Bitmap image, string source, string target)
{
    var sw = Stopwatch.StartNew();
    var all = await ocr.RecognizeAsync(image, source, new OcrOptions(true, enhance));
    var blocks = all.Where(b => TextLayout.WorthTranslating(b.Text, source, target)).ToList();
    if (Languages.IsAuto(source))
    {
        source = LanguageDetector.Detect(string.Join("\n", blocks.Select(b => b.Text))) ?? ocr.DetectedLanguage;
    }
    Console.WriteLine($"OCR: {blocks.Count} блоков за {sw.Elapsed.TotalSeconds:0.0} с ({ocr.LastInfo})");

    var tOcr = sw.Elapsed.TotalSeconds;
    var outcome = fake
        ? new TranslationOutcome { Texts = blocks.Select(b => FakeRu(b.Text)).ToArray(), Failed = new bool[blocks.Count], ProviderName = "fake" }
        : await translator.TranslateAsync(blocks.Select(b => b.Text).ToList(), source, target, CancellationToken.None);
    TextLayout.Arrange(blocks, all, image.Width, image.Height);
    for (int i = 0; i < blocks.Count; i++)
    {
        blocks[i].Translation = outcome.Texts[i];
        blocks[i].Failed = outcome.Failed[i];
        Console.WriteLine($"  [{blocks[i].X0:0},{blocks[i].Y0:0} {blocks[i].Width:0}x{blocks[i].Height:0} {blocks[i].Align} fh={blocks[i].FontHeight:0}] {blocks[i].Text}  →  {outcome.Texts[i]}");
    }
    if (outcome.Error != null) Console.WriteLine("  ! " + outcome.Error);
    var tTr = sw.Elapsed.TotalSeconds;

    var copy = new Bitmap(image);
    using (var g = Graphics.FromImage(copy))
        OverlayWindow.RenderLabels(g, blocks, 0, 0, style);
    Console.WriteLine($"Время: OCR {tOcr:0.00} с, перевод {tTr - tOcr:0.00} с, отрисовка {sw.Elapsed.TotalSeconds - tTr:0.00} с");
    return copy;
}

static string FakeRu(string text)
{
    var map = new Dictionary<char, string>
    {
        ['a'] = "а", ['b'] = "б", ['c'] = "ц", ['d'] = "д", ['e'] = "е", ['f'] = "ф", ['g'] = "г", ['h'] = "х", ['i'] = "и",
        ['j'] = "ж", ['k'] = "к", ['l'] = "л", ['m'] = "м", ['n'] = "н", ['o'] = "о", ['p'] = "п", ['q'] = "к", ['r'] = "р",
        ['s'] = "с", ['t'] = "т", ['u'] = "у", ['v'] = "в", ['w'] = "в", ['x'] = "кс", ['y'] = "ы", ['z'] = "з",
    };
    var sb = new System.Text.StringBuilder();
    foreach (var word in text.Split(' '))
    {
        if (sb.Length > 0) sb.Append(' ');
        foreach (var ch in word)
        {
            var lower = char.ToLowerInvariant(ch);
            var r = map.TryGetValue(lower, out var m) ? m : ch.ToString();
            sb.Append(char.IsUpper(ch) ? r.ToUpperInvariant() : r);
        }
        if (word.Length > 5) sb.Append("ой");
    }
    return sb.ToString();
}
