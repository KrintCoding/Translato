using System.Globalization;
using System.Text.Json;

namespace Translato.Core;

public sealed record UiLanguage(string Code, string Name)
{
    public override string ToString() => Name;
}

public static class Loc
{
    public static readonly IReadOnlyList<UiLanguage> Available =
    [
        new("en", "English"),
        new("zh-Hans", "简体中文"),
        new("ru", "Русский"),
        new("es", "Español"),
        new("pt-BR", "Português (Brasil)"),
        new("de", "Deutsch"),
        new("ja", "日本語"),
        new("fr", "Français"),
        new("pl", "Polski"),
        new("ko", "한국어"),
        new("tr", "Türkçe"),
        new("zh-Hant", "繁體中文"),
        new("uk", "Українська"),
        new("it", "Italiano"),
        new("kk", "Қазақша"),
    ];

    private static Dictionary<string, string> _current = new();
    private static Dictionary<string, string> _english = new();

    public static string Current { get; private set; } = "en";

    public static event Action? Changed;

    public static void Apply(string? setting)
    {
        var code = string.IsNullOrEmpty(setting) || setting == "system" ? Detect() : setting;
        if (Available.All(l => l.Code != code)) code = "en";
        _english = Read("en");
        _current = code == "en" ? _english : Read(code);
        bool changed = Current != code;
        Current = code;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(code);
        if (changed) Changed?.Invoke();
    }

    public static string Detect()
    {
        var c = SystemUiCulture();
        var name = c.Name;
        if (name.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
            return name.Contains("TW") || name.Contains("HK") || name.Contains("MO") || name.Contains("Hant") ? "zh-Hant" : "zh-Hans";
        if (name.StartsWith("pt", StringComparison.OrdinalIgnoreCase)) return "pt-BR";
        var two = c.TwoLetterISOLanguageName;
        return Available.Any(l => l.Code == two) ? two : "en";
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern ushort GetUserDefaultUILanguage();

    private static CultureInfo SystemUiCulture()
    {
        try
        {
            return CultureInfo.GetCultureInfo(GetUserDefaultUILanguage());
        }
        catch
        {
            return CultureInfo.InstalledUICulture;
        }
    }

    private static Dictionary<string, string> Read(string code)
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "Strings", code + ".json");
            return JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path)) ?? new();
        }
        catch (Exception e)
        {
            Log.Error($"Строки {code}", e);
            return new();
        }
    }

    public static string? TFor(string translationLang, string key)
    {
        var code = translationLang switch
        {
            "zh-CN" => "zh-Hans",
            "zh-TW" => "zh-Hant",
            "pt" => "pt-BR",
            _ => Languages.Primary(translationLang),
        };
        if (Available.All(l => l.Code != code)) return null;
        var strings = code == Current ? _current : code == "en" ? _english : Read(code);
        return strings.TryGetValue(key, out var s) ? s : null;
    }

    public static string T(string key) =>
        _current.TryGetValue(key, out var s) ? s : _english.TryGetValue(key, out var en) ? en : key;

    public static string F(string key, params object?[] args)
    {
        try
        {
            return string.Format(CultureInfo.CurrentUICulture, T(key), args);
        }
        catch (FormatException)
        {
            return T(key);
        }
    }
}
