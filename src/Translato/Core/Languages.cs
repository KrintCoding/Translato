namespace Translato.Core;

public sealed record Language(string Code, string NativeName, string EnglishName)
{
    public override string ToString() => NativeName;
}

public static class Languages
{
    public static readonly IReadOnlyList<Language> All =
    [
        new("en", "English", "English"),
        new("ru", "Русский", "Russian"),
        new("uk", "Українська", "Ukrainian"),
        new("be", "Беларуская", "Belarusian"),
        new("de", "Deutsch", "German"),
        new("fr", "Français", "French"),
        new("es", "Español", "Spanish"),
        new("it", "Italiano", "Italian"),
        new("pt", "Português", "Portuguese"),
        new("pl", "Polski", "Polish"),
        new("cs", "Čeština", "Czech"),
        new("nl", "Nederlands", "Dutch"),
        new("sv", "Svenska", "Swedish"),
        new("fi", "Suomi", "Finnish"),
        new("da", "Dansk", "Danish"),
        new("nb", "Norsk", "Norwegian"),
        new("tr", "Türkçe", "Turkish"),
        new("el", "Ελληνικά", "Greek"),
        new("hu", "Magyar", "Hungarian"),
        new("ro", "Română", "Romanian"),
        new("bg", "Български", "Bulgarian"),
        new("sr", "Српски", "Serbian"),
        new("kk", "Қазақ", "Kazakh"),
        new("ar", "العربية", "Arabic"),
        new("he", "עברית", "Hebrew"),
        new("hi", "हिन्दी", "Hindi"),
        new("id", "Bahasa Indonesia", "Indonesian"),
        new("vi", "Tiếng Việt", "Vietnamese"),
        new("th", "ไทย", "Thai"),
        new("ja", "日本語", "Japanese"),
        new("ko", "한국어", "Korean"),
        new("zh-CN", "中文 (简体)", "Chinese (Simplified)"),
        new("zh-TW", "中文 (繁體)", "Chinese (Traditional)"),
    ];

    public const string AutoCode = "auto";

    public static bool IsAuto(string? code) => string.Equals(code, AutoCode, StringComparison.OrdinalIgnoreCase);

    public static Language Auto => new(AutoCode, Loc.T("lang.auto"), "Auto-detect");

    public static Language Get(string code) =>
        IsAuto(code) ? Auto : All.FirstOrDefault(l => string.Equals(l.Code, code, StringComparison.OrdinalIgnoreCase)) ?? All[0];

    public static string ForCulture(string culture)
    {
        var primary = Primary(culture);
        if (primary == "zh")
            return new[] { "Hant", "TW", "HK", "MO" }.Any(p => culture.Contains(p, StringComparison.OrdinalIgnoreCase)) ? "zh-TW" : "zh-CN";
        if (primary is "no" or "nn") primary = "nb";
        return All.Any(l => l.Code == primary) ? primary : "en";
    }

    public static string Primary(string code) => code.Split('-')[0].ToLowerInvariant();

    public static bool NoSpaces(string code) => Primary(code) is "zh" or "ja" or "th";
}
