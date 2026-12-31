using System.Drawing;
using System.Drawing.Imaging;
using Microsoft.ML.OnnxRuntime;
using RapidOcrNet;
using SkiaSharp;
using Translato.Core;

namespace Translato.Ocr;

public static class RapidEngine
{
    public enum Model { Multi, Cyrillic, Korean }

    private static string Dir => Path.Combine(AppContext.BaseDirectory, "OcrModels");

    private static readonly RapidOcrOptions Options = RapidOcrOptions.PPOCRv6 with
    {
        DoAngle = false,
        LimitSideLen = 160,
        MaxSideLen = 2560,
        RecMaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount / 2, 4, 6),
        ReturnWordBox = true,
    };

    private const int LargeShot = 1_500_000;
    private static readonly TimeSpan IdleLimit = TimeSpan.FromMinutes(3), LargeLimit = TimeSpan.FromSeconds(15), CheckEvery = TimeSpan.FromMinutes(1);
    private static readonly object Gate = new();
    private static readonly Dictionary<Model, RapidOcr> Engines = new();
    private static Timer? _idleTimer;
    private static long _lastUse, _lastLarge;
    private static int _active;

    public static bool IsInstalled => File.Exists(Path.Combine(Dir, "PP-OCRv6_rec_small.onnx"));

    public static Model? ModelFor(string code) => Languages.Primary(code) switch
    {
        "ru" or "uk" or "be" or "bg" or "sr" or "kk" => Model.Cyrillic,
        "ko" => Model.Korean,
        "en" or "de" or "fr" or "es" or "it" or "pt" or "pl" or "cs" or "nl" or "sv" or "fi" or "da" or "nb"
            or "tr" or "hu" or "ro" or "id" or "vi" or "zh" or "ja" => Model.Multi,
        _ => null,
    };

    public static bool IsListed(string code) => ModelFor(code) != null && Languages.Primary(code) is not ("bg" or "sr" or "kk");

    public static string FallbackLanguage(Model m) => m switch { Model.Cyrillic => "ru", Model.Korean => "ko", _ => "en" };

    public static void Preload(Model m)
    {
        lock (Gate)
        {
            if (Engines.ContainsKey(m)) return;
        }
        try
        {
            Get(m);
            using var sample = new Bitmap(360, 64);
            using (var g = Graphics.FromImage(sample))
            using (var font = new Font("Segoe UI", 26, FontStyle.Regular, GraphicsUnit.Pixel))
            {
                g.Clear(Color.Black);
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.DrawString("Translato 1234", font, Brushes.White, 12, 12);
            }
            Recognize(sample, m);
        }
        catch (Exception e)
        {
            Log.Error("Загрузка модели распознавания", e);
        }
    }

    private static RapidOcr Get(Model m, bool use = false)
    {
        lock (Gate)
        {
            _lastUse = Environment.TickCount64;
            if (!Engines.TryGetValue(m, out var engine)) Engines[m] = engine = Load(m);
            _idleTimer ??= new Timer(_ => UnloadIdle(), null, CheckEvery, CheckEvery);
            if (use) _active++;
            return engine;
        }
    }

    private static void Release(bool large)
    {
        lock (Gate)
        {
            _active--;
            _lastUse = Environment.TickCount64;
            if (!large) return;
            _lastLarge = _lastUse;
            _idleTimer?.Change(LargeLimit, CheckEvery);
        }
    }

    private static void UnloadIdle()
    {
        List<Model> reload = [];
        lock (Gate)
        {
            if (Engines.Count == 0) return;
            long now = Environment.TickCount64;
            bool afterLarge = _lastLarge != 0 && now - _lastLarge >= LargeLimit.TotalMilliseconds - 100;
            if (!afterLarge && now - _lastUse < IdleLimit.TotalMilliseconds) return;
            if (_active > 0)
            {
                _idleTimer?.Change(TimeSpan.FromSeconds(1), CheckEvery);
                return;
            }
            _lastLarge = 0;
            if (now - _lastUse < IdleLimit.TotalMilliseconds) reload.AddRange(Engines.Keys);
            foreach (var engine in Engines.Values)
                lock (engine) engine.Dispose();
            Engines.Clear();
            _idleTimer?.Dispose();
            _idleTimer = null;
        }
        Memory.Trim();
        reload.ForEach(Preload);
    }

    private static RapidOcr Load(Model m)
    {
        {
            var (rec, dict) = m switch
            {
                Model.Cyrillic => ("eslav_PP-OCRv5_rec_mobile.onnx", "ppocrv5_eslav_dict.txt"),
                Model.Korean => ("korean_PP-OCRv5_rec_mobile.onnx", "ppocrv5_korean_dict.txt"),
                _ => ("PP-OCRv6_rec_small.onnx", "ppocrv6_dict.txt"),
            };
            var engine = new RapidOcr();
            using var session = RapidOcr.GetDefaultSessionOptions(Math.Clamp(Environment.ProcessorCount / 2, 1, 6));
            session.GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL;
            session.EnableMemoryPattern = false;
            session.AddSessionConfigEntry("session.intra_op.allow_spinning", "0");
            engine.InitModels(RapidOcrModelSet.PPOCRv6Small with
            {
                DetModelPath = Path.Combine(Dir, "PP-OCRv6_det_small.onnx"),
                ClsModelPath = Path.Combine(Dir, "ch_PP-LCNet_x0_25_textline_ori_cls_mobile.onnx"),
                RecModelPath = Path.Combine(Dir, rec),
                KeysPath = Path.Combine(Dir, dict),
            }, session);
            return engine;
        }
    }

    public static (List<List<TextLayout.Word>> Lines, double Confidence) Recognize(Bitmap shot, Model m, CancellationToken ct = default)
    {
        if (Math.Min(shot.Width, shot.Height) < MinSide) return ([], 0);
        using var sk = ToSkia(shot, out int padX, out int padY);
        var engine = Get(m, use: true);
        OcrResult result;
        try
        {
            result = Detect(engine, sk, ct);
        }
        finally
        {
            Release((long)shot.Width * shot.Height >= LargeShot);
        }

        double scoreSum = 0;
        int chars = 0;
        var found = new List<(RapidOcrNet.TextBlock Block, string Text, (double X0, double Y0, double X1, double Y1) Raw, (double X0, double Y0, double X1, double Y1) Tight)>();
        foreach (var block in result.TextBlocks)
        {
            var text = block.Text?.Trim() ?? "";
            if (text.Length == 0) continue;
            if (block.CharScores is { Length: > 0 } scores)
            {
                scoreSum += scores.Sum();
                chars += scores.Length;
            }
            var raw = Bounds(block.BoxPoints);
            found.Add((block, text, raw, Tighten(sk, raw.X0, raw.Y0, raw.X1, raw.Y1)));
        }

        var ratios = found.Select(f => (f.Tight.Y1 - f.Tight.Y0) / Math.Max(1, f.Raw.Y1 - f.Raw.Y0)).OrderBy(r => r).ToList();
        double ratio = ratios.Count > 0 ? ratios[ratios.Count / 2] : 1;

        var lines = new List<List<TextLayout.Word>>();
        foreach (var (block, text, rawBox, tight) in found)
        {
            double tx0 = tight.X0, tx1 = tight.X1, ty0 = tight.Y0;
            double ty1 = tight.Y1 < rawBox.Y1 - 0.5 || tight.Y0 > rawBox.Y0 + 0.5
                ? tight.Y1
                : Math.Max(ty0 + 1, ty0 + (rawBox.Y1 - rawBox.Y0) * ratio);
            var words = block.WordResults?
                .Where(w => !string.IsNullOrWhiteSpace(w.Text))
                .Select(w =>
                {
                    var (a, _, c, _) = Bounds(w.BoxPoints);
                    return new TextLayout.Word(w.Text.Trim(), Math.Max(a, tx0), ty0, Math.Min(c, tx1), ty1);
                })
                .Where(w => w.X1 > w.X0)
                .ToList();
            if (words is not { Count: > 0 }) words = SplitLine(text, tx0, ty0, tx1, ty1);
            lines.Add(words.Select(w => new TextLayout.Word(w.Text, w.X0 - padX, w.Y0 - padY, w.X1 - padX, w.Y1 - padY)).ToList());
        }
        return (lines, chars > 0 ? scoreSum / chars : 0);
    }

    private const int MinSide = 8;
    private const int MaxAspect = 16;

    private static OcrResult Detect(RapidOcr engine, SKBitmap sk, CancellationToken ct)
    {
        OcrResult? result = null;
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                lock (engine) result = engine.Detect(sk, Options, ct);
            }
            catch (Exception e)
            {
                error = e;
            }
        }, 64 * 1024 * 1024) { IsBackground = true, Name = "Translato OCR" };
        thread.Start();
        thread.Join();
        if (error != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(error);
        return result!;
    }

    private static List<TextLayout.Word> SplitLine(string text, double x0, double y0, double x1, double y1)
    {
        var parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        double perChar = (x1 - x0) / Math.Max(1, text.Length);
        var words = new List<TextLayout.Word>();
        int pos = 0;
        foreach (var p in parts)
        {
            int start = text.IndexOf(p, pos, StringComparison.Ordinal);
            pos = start + p.Length;
            words.Add(new TextLayout.Word(p, x0 + start * perChar, y0, x0 + pos * perChar, y1));
        }
        return words;
    }

    private static unsafe (double X0, double Y0, double X1, double Y1) Tighten(SKBitmap sk, double fx0, double fy0, double fx1, double fy1)
    {
        int w = sk.Width, h = sk.Height;
        int x0 = Math.Clamp((int)fx0, 0, w - 1), x1 = Math.Clamp((int)Math.Ceiling(fx1), x0 + 1, w);
        int y0 = Math.Clamp((int)fy0, 0, h - 1), y1 = Math.Clamp((int)Math.Ceiling(fy1), y0 + 1, h);
        int bw = x1 - x0, bh = y1 - y0;
        if (bw < 4 || bh < 4) return (fx0, fy0, fx1, fy1);

        byte* px = (byte*)sk.GetPixels();
        int stride = sk.RowBytes;
        int Lum(int x, int y)
        {
            byte* p = px + (long)y * stride + x * 4;
            return (p[2] * 299 + p[1] * 587 + p[0] * 114) / 1000;
        }

        var edge = new List<int>(2 * (bw + bh));
        for (int x = x0; x < x1; x++) { edge.Add(Lum(x, y0)); edge.Add(Lum(x, y1 - 1)); }
        for (int y = y0; y < y1; y++) { edge.Add(Lum(x0, y)); edge.Add(Lum(x1 - 1, y)); }
        edge.Sort();
        int back = edge[edge.Count / 2];

        var ink = new bool[bh, bw];
        for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
                ink[y - y0, x - x0] = Math.Abs(Lum(x, y) - back) > 60;
        var ruleCol = new bool[bw];
        for (int x = 0; x < bw; x++)
        {
            int run = 0, best = 0;
            for (int y = 0; y < bh; y++) best = Math.Max(best, run = ink[y, x] ? run + 1 : 0);
            ruleCol[x] = best >= 0.7 * bh;
        }
        var cols = new int[bw];
        var rows = new int[bh];
        for (int y = 0; y < bh; y++)
        {
            int run = 0, best = 0;
            for (int x = 0; x < bw; x++)
                if (ink[y, x])
                {
                    if (!ruleCol[x]) rows[y]++;
                    best = Math.Max(best, ++run);
                }
                else run = 0;
            if (best >= 0.9 * bw) rows[y] = 0;
        }

        int rowMin = Math.Max(1, bw / 100), colMin = 1;
        int peak = bh / 4;
        for (int y = bh / 4; y < bh - bh / 4; y++)
            if (rows[y] > rows[peak]) peak = y;
        if (rows[peak] < rowMin) return (fx0, fy0, fx1, fy1);
        int core = Math.Max(rowMin, rows[peak] / 6);
        int top = peak, bottom = peak;
        while (top > 0 && rows[top - 1] >= core) top--;
        while (bottom < bh - 1 && rows[bottom + 1] >= core) bottom++;
        int reach = Math.Max(2, (int)Math.Ceiling(0.6 * (bottom - top + 1)));
        int coreTop = top, coreBottom = bottom;
        while (top > 0 && coreTop - top < reach && rows[top - 1] > 0) top--;
        while (bottom < bh - 1 && bottom - coreBottom < reach && rows[bottom + 1] > 0) bottom++;
        for (int x = 0; x < bw; x++)
        {
            cols[x] = 0;
            if (ruleCol[x]) continue;
            for (int y = top; y <= bottom; y++)
                if (ink[y, x]) cols[x]++;
        }
        int left = Array.FindIndex(cols, c => c >= colMin), right = Array.FindLastIndex(cols, c => c >= colMin);
        if (top < 0 || left < 0) return (fx0, fy0, fx1, fy1);
        if (bottom - top + 1 >= bh - 1 && right - left + 1 >= bw - 1) return (fx0, fy0, fx1, fy1);
        return (x0 + left, y0 + top, x0 + right + 1, y0 + bottom + 1);
    }

    private static (double X0, double Y0, double X1, double Y1) Bounds(SKPointI[]? pts)
    {
        if (pts is not { Length: > 0 }) return (0, 0, 0, 0);
        return (pts.Min(p => p.X), pts.Min(p => p.Y), pts.Max(p => p.X), pts.Max(p => p.Y));
    }

    private static unsafe SKBitmap ToSkia(Bitmap bmp, out int padX, out int padY)
    {
        int w = bmp.Width, h = bmp.Height;
        padX = w * MaxAspect < h ? (h / MaxAspect - w + 1) / 2 : 0;
        padY = h * MaxAspect < w ? (w / MaxAspect - h + 1) / 2 : 0;
        int sw = w + 2 * padX, sh = h + 2 * padY;
        var sk = new SKBitmap(new SKImageInfo(sw, sh, SKColorType.Bgra8888, SKAlphaType.Opaque));
        var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            byte* dst = (byte*)sk.GetPixels();
            int dstStride = sk.RowBytes;
            if (padX > 0 || padY > 0)
            {
                byte* first = (byte*)data.Scan0;
                uint fill = 0xFF000000u | (uint)(first[2] << 16) | (uint)(first[1] << 8) | first[0];
                for (int y = 0; y < sh; y++)
                {
                    uint* row = (uint*)(dst + (long)y * dstStride);
                    for (int x = 0; x < sw; x++) row[x] = fill;
                }
            }
            for (int y = 0; y < h; y++)
            {
                byte* src = (byte*)data.Scan0 + (long)y * data.Stride;
                byte* row = dst + (long)(y + padY) * dstStride + padX * 4;
                Buffer.MemoryCopy(src, row, w * 4, w * 4);
                for (int x = 3; x < w * 4; x += 4) row[x] = 255;
            }
        }
        finally
        {
            bmp.UnlockBits(data);
        }
        return sk;
    }
}
