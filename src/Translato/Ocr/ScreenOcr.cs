using System.Drawing;
using Translato.Core;
using Translato.Native;

namespace Translato.Ocr;

public sealed class ScreenOcr
{
    private readonly WindowsOcr _windows = new();
    private RapidEngine.Model _lastAuto = RapidEngine.Model.Multi;

    public static bool UseBuiltin => SettingsStore.Current.OcrEngine != "windows" && RapidEngine.IsInstalled;

    public static bool IsAvailable(string code)
    {
        if (Languages.IsAuto(code)) return UseBuiltin || WindowsOcr.InstalledLanguages.Count > 0;
        return (UseBuiltin && RapidEngine.ModelFor(code) != null) || WindowsOcr.IsAvailable(code) || WindowsOcr.FindSimilar(code) != null;
    }

    public string DetectedLanguage { get; private set; } = "en";

    public string LastInfo { get; private set; } = "";

    public async Task<List<TextBlock>> RecognizeAsync(RECT area, string sourceLang, OcrOptions options, CancellationToken ct = default)
    {
        using var shot = WindowsOcr.CaptureUnderOverlay(area);
        return await RecognizeAsync(shot, sourceLang, options, ct);
    }

    public async Task<List<TextBlock>> RecognizeAsync(Bitmap shot, string sourceLang, OcrOptions options, CancellationToken ct = default)
    {
        bool auto = Languages.IsAuto(sourceLang);
        var model = auto ? null : RapidEngine.ModelFor(sourceLang);
        if (!UseBuiltin || (!auto && model == null))
        {
            var blocks = await _windows.RecognizeAsync(shot, sourceLang, options);
            DetectedLanguage = _windows.DetectedLanguage;
            LastInfo = "Windows OCR: " + _windows.LastInfo;
            return blocks;
        }

        List<List<TextLayout.Word>> lines;
        RapidEngine.Model used;
        string trace;
        if (auto) (lines, used, trace) = PickAuto(shot, ct);
        else
        {
            used = model!.Value;
            double conf;
            (lines, conf) = RapidEngine.Recognize(shot, used, ct);
            trace = $"{used} {conf:0.00}";
        }

        string code = auto ? RapidEngine.FallbackLanguage(used) : sourceLang;
        List<TextBlock> result;
        if (used == RapidEngine.Model.Multi && auto)
        {
            var letters = lines.SelectMany(l => l).SelectMany(w => w.Text).Where(char.IsLetter).ToList();
            int wide = letters.Count(TextLayout.Wide);
            result = TextLayout.BuildBlocks(lines, wide * 2 > letters.Count, mixed: wide > 0);
        }
        else result = TextLayout.BuildBlocks(lines, Languages.NoSpaces(code));
        WindowsOcr.SampleColors(shot, result);
        DetectedLanguage = auto
            ? LanguageDetector.Detect(string.Join("\n", result.Select(b => b.Text))) ?? code
            : sourceLang;
        LastInfo = $"PaddleOCR: {trace}, язык: {DetectedLanguage}";
        return result;
    }

    private (List<List<TextLayout.Word>> Lines, RapidEngine.Model Model, string Trace) PickAuto(Bitmap shot, CancellationToken ct)
    {
        var order = new[] { _lastAuto }.Concat(Enum.GetValues<RapidEngine.Model>().Where(m => m != _lastAuto)).ToList();
        (List<List<TextLayout.Word>> Lines, RapidEngine.Model Model)? best = null;
        double bestScore = double.MinValue;
        var trace = new List<string>();
        foreach (var m in order)
        {
            var (lines, conf) = RapidEngine.Recognize(shot, m, ct);
            if (lines.Count == 0 && best == null) return (lines, m, $"{m}: текста нет");
            double score = WindowsOcr.AutoScore(lines) * conf;
            trace.Add($"{m}={score:0}/{conf:0.00}");
            if (score > bestScore)
            {
                bestScore = score;
                best = (lines, m);
            }
            if (score > 0 && (conf >= 0.9 || (m == _lastAuto && conf >= 0.7))) break;
        }
        _lastAuto = best!.Value.Model;
        return (best.Value.Lines, best.Value.Model, string.Join(" ", trace));
    }
}
