using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices.WindowsRuntime;
using Translato.Core;
using Translato.Native;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using WinLanguage = Windows.Globalization.Language;

namespace Translato.Ocr;

public sealed class WindowsOcr
{
    private readonly Dictionary<string, OcrEngine?> _engines = new();

    public static IReadOnlyList<WinLanguage> InstalledLanguages => OcrEngine.AvailableRecognizerLanguages.ToList();

    public static WinLanguage? FindLanguage(string code)
    {
        var primary = Languages.Primary(code);
        var candidates = OcrEngine.AvailableRecognizerLanguages
            .Where(l => string.Equals(l.LanguageTag.Split('-')[0], primary, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (candidates.Count == 0) return null;
        if (primary == "zh")
        {
            var script = code.EndsWith("TW", StringComparison.OrdinalIgnoreCase) ? "Hant" : "Hans";
            return candidates.FirstOrDefault(l => l.LanguageTag.Contains(script, StringComparison.OrdinalIgnoreCase)) ?? candidates[0];
        }
        return candidates[0];
    }

    public static bool IsAvailable(string code) => FindLanguage(code) != null;

    public static WinLanguage? FindSimilar(string code)
    {
        var script = LanguageDetector.ScriptOf(code);
        if (script == LanguageDetector.Script.None) return null;
        var preferred = script switch { LanguageDetector.Script.Latin => "en", LanguageDetector.Script.Cyrillic => "ru", _ => "" };
        var same = OcrEngine.AvailableRecognizerLanguages
            .Where(l => LanguageDetector.ScriptOf(l.LanguageTag) == script)
            .ToList();
        return same.FirstOrDefault(l => Languages.Primary(l.LanguageTag) == preferred) ?? same.FirstOrDefault();
    }

    private static int _languagesVersion;
    private int _enginesVersion;

    public static void LanguagesChanged()
    {
        Interlocked.Increment(ref _languagesVersion);
        _autoCandidates = null;
    }

    private OcrEngine GetEngine(string code)
    {
        lock (_engines)
        {
            if (_enginesVersion != _languagesVersion)
            {
                _engines.Clear();
                _enginesVersion = _languagesVersion;
            }
            if (!_engines.TryGetValue(code, out var engine))
            {
                var lang = FindLanguage(code) ?? FindSimilar(code);
                engine = lang != null ? OcrEngine.TryCreateFromLanguage(lang) : null;
                _engines[code] = engine;
            }
            return engine ?? OcrEngine.TryCreateFromUserProfileLanguages()
                ?? throw new InvalidOperationException(Loc.T("err.noOcr"));
        }
    }

    public string LastInfo { get; private set; } = "";

    public async Task<List<TextBlock>> RecognizeAsync(RECT area, string sourceLang, OcrOptions options)
    {
        using var shot = Capture(area);
        return await RecognizeAsync(shot, sourceLang, options);
    }

    public static Bitmap Capture(RECT area)
    {
        int w = Math.Max(1, area.Width), h = Math.Max(1, area.Height);
        var shot = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(shot))
        {
            IntPtr dstDc = g.GetHdc();
            IntPtr screenDc = Win32.GetDC(IntPtr.Zero);
            try
            {
                Win32.BitBlt(dstDc, 0, 0, w, h, screenDc, area.Left, area.Top, 0x00CC0020 | 0x40000000);
            }
            finally
            {
                Win32.ReleaseDC(IntPtr.Zero, screenDc);
                g.ReleaseHdc(dstDc);
            }
        }
        return shot;
    }

    private static IntPtr _readable;

    public static Bitmap CaptureUnderOverlay(RECT area)
    {
        if (!Win32.ShowInCapture) return Capture(area);
        var target = Win32.ForeignWindowAt(area.Left + area.Width / 2, area.Top + area.Height / 2);
        if (target == IntPtr.Zero || !Win32.GetWindowRect(target, out var wr) || wr.Width <= 0 || wr.Height <= 0 ||
            area.Left < wr.Left || area.Top < wr.Top || area.Right > wr.Right || area.Bottom > wr.Bottom)
            return Win32.WithoutOverlays(() => Capture(area));
        var shot = WindowCapture.TryCapture(target, area);
        if (shot == null) return Win32.WithoutOverlays(() => Capture(area));
        if (!IsBlank(shot))
        {
            _readable = target;
            return shot;
        }
        if (_readable == target) return shot;
        shot.Dispose();
        return Win32.WithoutOverlays(() => Capture(area));
    }

    private static bool IsBlank(Bitmap bmp)
    {
        int stepX = Math.Max(1, bmp.Width / 24), stepY = Math.Max(1, bmp.Height / 12);
        var first = bmp.GetPixel(0, 0);
        for (int y = 0; y < bmp.Height; y += stepY)
            for (int x = 0; x < bmp.Width; x += stepX)
                if (bmp.GetPixel(x, y) != first) return false;
        return true;
    }

    public static (long Full, long Coarse) Fingerprints(Bitmap bmp) =>
        (Fingerprint(bmp), Fingerprint(bmp, Math.Max(1, bmp.Width / 96), Math.Max(1, bmp.Height / 64)));

    public static long Fingerprint(Bitmap bmp, int stepX = 1, int stepY = 1)
    {
        var data = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            long hash = 17;
            unsafe
            {
                for (int y = 0; y < data.Height; y += stepY)
                {
                    var row = (uint*)((byte*)data.Scan0 + (long)y * data.Stride);
                    for (int x = 0; x < data.Width; x += stepX)
                        hash = hash * 31 + (row[x] & 0xF0F0F0);
                }
            }
            return hash;
        }
        finally
        {
            bmp.UnlockBits(data);
        }
    }

    public async Task<List<TextBlock>> RecognizeAsync(Bitmap shot, string sourceLang, OcrOptions options)
    {
        int w = shot.Width, h = shot.Height;

        double maxDim = OcrEngine.MaxImageDimension;
        double scale = options.Upscale && (long)w * h <= 2_000_000 ? 2.0 : 1.0;
        scale = Math.Min(scale, maxDim / Math.Max(w, h));
        int sw = Math.Max(1, (int)(w * scale)), sh = Math.Max(1, (int)(h * scale));

        byte[] pixels;
        using (var scaled = new Bitmap(sw, sh, PixelFormat.Format32bppArgb))
        {
            using (var g = Graphics.FromImage(scaled))
            {
                g.InterpolationMode = Math.Abs(scale - 1.0) > 0.01 ? InterpolationMode.HighQualityBicubic : InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(shot, 0, 0, sw, sh);
            }
            pixels = ReadPixels(scaled);
        }

        OcrEngine engine;
        string ocrLang;
        List<List<TextLayout.Word>> colorLines;
        if (Languages.IsAuto(sourceLang))
        {
            (engine, ocrLang, colorLines) = await PickEngineAsync(pixels, sw, sh, scale);
        }
        else
        {
            engine = GetEngine(sourceLang);
            ocrLang = sourceLang;
            colorLines = await RunAsync(engine, pixels, sw, sh, scale);
        }
        var passes = new List<(string Name, List<List<TextLayout.Word>> Lines)> { ("color", colorLines) };
        if (options.Enhance)
        {
            var gray = ContrastGray(pixels, out bool inverted);
            passes.Add((inverted ? "gray-inverted" : "gray", await RunAsync(engine, gray, sw, sh, scale)));
            passes.Add(("binary", await RunAsync(engine, Binarize(gray), sw, sh, scale)));
        }

        var ordered = passes.OrderByDescending(p => Score(p.Lines)).ToList();
        var merged = new List<List<TextLayout.Word>>(ordered[0].Lines);
        int added = 0;
        foreach (var (_, lines) in ordered.Skip(1))
        {
            foreach (var line in lines)
            {
                if (Score([line]) < 2) continue;
                bool overlaps = line.Any(word => merged.Any(m => m.Any(o => Overlap(word, o) > 0.3)));
                if (overlaps) continue;
                merged.Add(line);
                added++;
            }
        }
        var blocks = TextLayout.BuildBlocks(merged, Languages.NoSpaces(ocrLang),
            rtl: LanguageDetector.ScriptOf(ocrLang) is LanguageDetector.Script.Arabic or LanguageDetector.Script.Hebrew);
        SampleColors(shot, blocks);
        DetectedLanguage = Languages.IsAuto(sourceLang)
            ? LanguageDetector.Detect(string.Join("\n", blocks.Select(b => b.Text))) ?? ocrLang
            : sourceLang;
        LastInfo = $"проходов: {passes.Count}, основа: {ordered[0].Name}" + (added > 0 ? $", добавлено строк: {added}" : "") +
                   (Languages.IsAuto(sourceLang) ? $", распознаватель: {ocrLang} ({_autoTrace.Trim()}), язык: {DetectedLanguage}" : "");
        return blocks;
    }

    public string DetectedLanguage { get; private set; } = "en";

    private async Task<(OcrEngine Engine, string Code, List<List<TextLayout.Word>> Lines)> PickEngineAsync(
        byte[] pixels, int w, int h, double scale)
    {
        var candidates = AutoCandidates();
        if (candidates.Count == 0)
        {
            var fallback = OcrEngine.TryCreateFromUserProfileLanguages() ?? throw new InvalidOperationException(Loc.T("err.noOcr"));
            var code = CodeOf(fallback.RecognizerLanguage.LanguageTag);
            return (fallback, code, await RunAsync(fallback, pixels, w, h, scale));
        }
        _autoTrace = "";
        (OcrEngine Engine, string Code, List<List<TextLayout.Word>> Lines)? best = null;
        double bestScore = -1;
        foreach (var code in candidates)
        {
            var engine = GetEngine(code);
            var lines = await RunAsync(engine, pixels, w, h, scale);
            double score = AutoScore(lines);
            _autoTrace += $"{code}={score:0} ";
            if (score > bestScore)
            {
                bestScore = score;
                best = (engine, code, lines);
            }
        }
        return best!.Value;
    }

    private string _autoTrace = "";

    private static List<string>? _autoCandidates;

    private static List<string> AutoCandidates()
    {
        if (_autoCandidates != null) return _autoCandidates;
        var codes = OcrEngine.AvailableRecognizerLanguages.Select(l => CodeOf(l.LanguageTag)).Distinct().ToList();
        var result = new List<string>();
        foreach (var group in new[] { "Latin", "Cyrillic", "Kana", "Hangul", "Han", "Greek", "Arabic" })
        {
            var inGroup = codes.Where(c => GroupOf(c) == group).ToList();
            if (inGroup.Count == 0) continue;
            var preferred = group switch { "Latin" => "en", "Cyrillic" => "ru", "Han" => "zh-CN", _ => "" };
            result.Add(inGroup.Contains(preferred) ? preferred : inGroup[0]);
        }
        return _autoCandidates = result;
    }

    private static string GroupOf(string code) => LanguageDetector.ScriptOf(code).ToString();

    private static string CodeOf(string tag)
    {
        var primary = tag.Split('-')[0].ToLowerInvariant();
        if (primary != "zh") return primary;
        return tag.Contains("Hant", StringComparison.OrdinalIgnoreCase) || tag.EndsWith("TW") || tag.EndsWith("HK") ? "zh-TW" : "zh-CN";
    }

    private static bool HasCaseFlip(string word)
    {
        for (int i = 1; i < word.Length; i++)
            if (char.IsLower(word[i - 1]) && char.IsUpper(word[i])) return true;
        return false;
    }

    internal static double AutoScore(List<List<TextLayout.Word>> lines)
    {
        double score = 0;
        var text = new System.Text.StringBuilder();
        foreach (var line in lines)
        {
            foreach (var word in line)
            {
                text.Append(word.Text).Append(' ');
                int letters = word.Text.Count(char.IsLetter);
                if (letters == 0) continue;
                var scripts = word.Text.Where(char.IsLetter).Select(LanguageDetector.Of).Distinct().ToList();
                bool cjk = scripts.Count == 1 && scripts[0] is LanguageDetector.Script.Han or LanguageDetector.Script.Kana or LanguageDetector.Script.Hangul;
                if (scripts.Count > 1 && !scripts.All(s => s is LanguageDetector.Script.Han or LanguageDetector.Script.Kana))
                    score -= letters;
                else if (HasCaseFlip(word.Text))
                    score -= letters;
                else if (letters >= 0.8 * word.Text.Length && (letters >= 2 || cjk)) score += letters;
                else if (letters == 1 && word.Text.Length == 1) score += 0.5;
            }
            text.Append('\n');
        }
        return score + 4 * LanguageDetector.CommonWordHits(text.ToString());
    }

    internal static void SampleColors(Bitmap shot, List<TextBlock> blocks)
    {
        int w = shot.Width, h = shot.Height;
        var data = shot.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            int stride = data.Stride;
            var px = new byte[stride * h];
            System.Runtime.InteropServices.Marshal.Copy(data.Scan0, px, 0, px.Length);
            Color At(int x, int y)
            {
                x = Math.Clamp(x, 0, w - 1);
                y = Math.Clamp(y, 0, h - 1);
                int i = y * stride + x * 4;
                return Color.FromArgb(px[i + 2], px[i + 1], px[i]);
            }

            foreach (var b in blocks)
            {
                int pad = (int)Math.Max(3, b.LineHeight * 0.3);
                int x0 = (int)b.X0 - pad, y0 = (int)b.Y0 - pad, x1 = (int)b.X1 + pad, y1 = (int)b.Y1 + pad;
                var ring = new List<Color>();
                for (int x = x0; x <= x1; x += 2) { ring.Add(At(x, y0)); ring.Add(At(x, y1)); }
                for (int y = y0; y <= y1; y += 2) { ring.Add(At(x0, y)); ring.Add(At(x1, y)); }
                static int Med(IEnumerable<int> v) { var s = v.OrderBy(t => t).ToList(); return s[s.Count / 2]; }
                var back = Color.FromArgb(Med(ring.Select(c => (int)c.R)), Med(ring.Select(c => (int)c.G)), Med(ring.Select(c => (int)c.B)));

                var inside = new List<(Color C, int D)>();
                for (int y = (int)b.Y0; y < (int)b.Y1; y += 1)
                    for (int x = (int)b.X0; x < (int)b.X1; x += 2)
                    {
                        var c = At(x, y);
                        inside.Add((c, Math.Abs(c.R - back.R) + Math.Abs(c.G - back.G) + Math.Abs(c.B - back.B)));
                    }
                var ink = inside.OrderByDescending(t => t.D).Take(Math.Max(1, inside.Count / 12)).ToList();
                Color fore;
                if (ink.Count == 0 || ink.Average(t => t.D) < 90)
                    fore = back.GetBrightness() < 0.5f ? Color.White : Color.FromArgb(20, 20, 20);
                else
                    fore = Color.FromArgb((int)ink.Average(t => t.C.R), (int)ink.Average(t => t.C.G), (int)ink.Average(t => t.C.B));
                b.SampledBack = back;
                b.SampledFore = fore;
            }
        }
        finally
        {
            shot.UnlockBits(data);
        }
    }

    private static byte[] ReadPixels(Bitmap bmp)
    {
        int w = bmp.Width, h = bmp.Height;
        var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            var bytes = new byte[w * h * 4];
            for (int y = 0; y < h; y++)
                System.Runtime.InteropServices.Marshal.Copy(data.Scan0 + y * data.Stride, bytes, y * w * 4, w * 4);
            for (int i = 3; i < bytes.Length; i += 4) bytes[i] = 255;
            return bytes;
        }
        finally
        {
            bmp.UnlockBits(data);
        }
    }

    private static async Task<List<List<TextLayout.Word>>> RunAsync(OcrEngine engine, byte[] bgra, int w, int h, double scale)
    {
        using var bitmap = SoftwareBitmap.CreateCopyFromBuffer(bgra.AsBuffer(), BitmapPixelFormat.Bgra8, w, h, BitmapAlphaMode.Premultiplied);
        var result = await engine.RecognizeAsync(bitmap);
        return result.Lines.Select(line => line.Words.Select(word => new TextLayout.Word(
            word.Text,
            word.BoundingRect.X / scale,
            word.BoundingRect.Y / scale,
            (word.BoundingRect.X + word.BoundingRect.Width) / scale,
            (word.BoundingRect.Y + word.BoundingRect.Height) / scale)).ToList()).ToList();
    }

    private static byte[] ContrastGray(byte[] bgra, out bool inverted)
    {
        int n = bgra.Length / 4;
        var lum = new byte[n];
        var hist = new int[256];
        for (int i = 0, p = 0; i < n; i++, p += 4)
        {
            byte v = (byte)((bgra[p + 2] * 299 + bgra[p + 1] * 587 + bgra[p] * 114) / 1000);
            lum[i] = v;
            hist[v]++;
        }
        int lo = Percentile(hist, n, 0.02), hi = Percentile(hist, n, 0.98), median = Percentile(hist, n, 0.5);
        if (hi - lo < 16) { lo = 0; hi = 255; }
        inverted = median < 110;
        var outp = new byte[bgra.Length];
        for (int i = 0, p = 0; i < n; i++, p += 4)
        {
            int v = Math.Clamp((lum[i] - lo) * 255 / (hi - lo), 0, 255);
            if (inverted) v = 255 - v;
            outp[p] = outp[p + 1] = outp[p + 2] = (byte)v;
            outp[p + 3] = 255;
        }
        return outp;
    }

    private static byte[] Binarize(byte[] gray)
    {
        int n = gray.Length / 4;
        var hist = new int[256];
        for (int p = 0; p < gray.Length; p += 4) hist[gray[p]]++;
        double sum = 0;
        for (int t = 0; t < 256; t++) sum += t * hist[t];
        double sumB = 0, best = -1;
        int wB = 0, threshold = 128;
        for (int t = 0; t < 256; t++)
        {
            wB += hist[t];
            if (wB == 0) continue;
            int wF = n - wB;
            if (wF == 0) break;
            sumB += t * hist[t];
            double mB = sumB / wB, mF = (sum - sumB) / wF;
            double between = (double)wB * wF * (mB - mF) * (mB - mF);
            if (between > best) { best = between; threshold = t; }
        }
        var outp = new byte[gray.Length];
        for (int p = 0; p < gray.Length; p += 4)
        {
            byte v = gray[p] > threshold ? (byte)255 : (byte)0;
            outp[p] = outp[p + 1] = outp[p + 2] = v;
            outp[p + 3] = 255;
        }
        return outp;
    }

    private static int Percentile(int[] hist, int total, double q)
    {
        long target = (long)(total * q), acc = 0;
        for (int i = 0; i < 256; i++)
        {
            acc += hist[i];
            if (acc >= target) return i;
        }
        return 255;
    }

    private static int Score(IEnumerable<List<TextLayout.Word>> lines)
    {
        int score = 0;
        foreach (var line in lines)
            foreach (var word in line)
            {
                int letters = word.Text.Count(char.IsLetter);
                if (letters >= 2 && letters >= 0.6 * word.Text.Length) score += letters;
            }
        return score;
    }

    private static double Overlap(TextLayout.Word a, TextLayout.Word b)
    {
        double ix = Math.Min(a.X1, b.X1) - Math.Max(a.X0, b.X0), iy = Math.Min(a.Y1, b.Y1) - Math.Max(a.Y0, b.Y0);
        if (ix <= 0 || iy <= 0) return 0;
        double areaA = (a.X1 - a.X0) * (a.Y1 - a.Y0), areaB = (b.X1 - b.X0) * (b.Y1 - b.Y0);
        return ix * iy / Math.Max(1, Math.Min(areaA, areaB));
    }
}

public sealed record OcrOptions(bool Upscale = true, bool Enhance = true);
