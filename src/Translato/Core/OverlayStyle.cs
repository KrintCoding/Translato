using System.Drawing;
using System.Globalization;

namespace Translato.Core;

public sealed class OverlayStyle
{
    public string FontFamily { get; set; } = "Segoe UI";
    public bool Bold { get; set; }
    public double FontScale { get; set; } = 1.0;
    public string TextColor { get; set; } = "#FFFFFF";
    public string BackColor { get; set; } = "#000000";
    public double BackOpacity { get; set; } = 0.85;
    public double Outline { get; set; }
    public string OutlineColor { get; set; } = "#000000";
    public bool Shadow { get; set; } = true;
    public double CornerRadius { get; set; } = 8;
    public bool Border { get; set; }
    public bool MatchColors { get; set; }
    public bool ShowOriginal { get; set; }
    public bool OriginalGrouped { get; set; }
    public bool ShowRomaji { get; set; }

    public OverlayStyle Clone() => (OverlayStyle)MemberwiseClone();

    public static Color ParseColor(string hex, Color fallback)
    {
        hex = hex.Trim().TrimStart('#');
        if (hex.Length == 6 && uint.TryParse(hex, NumberStyles.HexNumber, null, out var rgb))
            return Color.FromArgb(255, (int)(rgb >> 16) & 0xFF, (int)(rgb >> 8) & 0xFF, (int)rgb & 0xFF);
        return fallback;
    }

    public static string ToHex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    public static bool TryParseColorText(string text, out Color color)
    {
        color = Color.Empty;
        var t = text.Trim().ToLowerInvariant();
        if (t.Length == 0) return false;
        var hex = t.TrimStart('#');
        if (hex.Length is 3 or 6 && hex.All(Uri.IsHexDigit))
        {
            if (hex.Length == 3) hex = string.Concat(hex.Select(ch => $"{ch}{ch}"));
            var rgb = uint.Parse(hex, NumberStyles.HexNumber);
            color = Color.FromArgb(255, (int)(rgb >> 16) & 0xFF, (int)(rgb >> 8) & 0xFF, (int)rgb & 0xFF);
            return true;
        }
        var nums = System.Text.RegularExpressions.Regex.Matches(t, @"\d+(\.\d+)?").Select(m => m.Value).ToList();
        if (nums.Count is 3 or 4 && nums.Take(3).All(n => int.TryParse(n, out var v) && v is >= 0 and <= 255))
        {
            color = Color.FromArgb(255, int.Parse(nums[0]), int.Parse(nums[1]), int.Parse(nums[2]));
            return true;
        }
        return false;
    }

    public static readonly IReadOnlyList<(string Key, OverlayStyle Style)> Presets =
    [
        ("style.preset.glass", new OverlayStyle()),
        ("style.preset.subtitles", new OverlayStyle
        {
            Bold = true, BackColor = "#000000", BackOpacity = 0.88, Outline = 2, OutlineColor = "#000000", Shadow = true, Border = false, CornerRadius = 4,
        }),
        ("style.preset.light", new OverlayStyle
        {
            TextColor = "#1A1A1A", BackColor = "#F7F7F7", BackOpacity = 1, Shadow = false, Border = false, CornerRadius = 6,
        }),
    ];

    public bool IsLegacyClassic =>
        BackColor == "#1C1C1F" && Math.Abs(BackOpacity - 1) < 0.01 && Border && !Shadow && Outline == 0 &&
        Math.Abs(CornerRadius - 6) < 0.01 && TextColor == "#FFFFFF" && !MatchColors;

    public static readonly IReadOnlyList<string> Fonts =
    [
        "Segoe UI", "Segoe UI Variable Display", "Arial", "Bahnschrift", "Calibri", "Cambria", "Candara",
        "Comic Sans MS", "Consolas", "Corbel", "Georgia", "Impact", "Tahoma", "Times New Roman",
        "Trebuchet MS", "Verdana", "Microsoft YaHei UI", "Yu Gothic UI", "Malgun Gothic",
    ];
}
