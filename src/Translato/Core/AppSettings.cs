using System.Text.Json;
using System.Text.Json.Serialization;

namespace Translato.Core;

public sealed class HotkeyBinding
{
    public string Kind { get; set; } = "key";
    public uint Vk { get; set; } = 0x77;
    public uint Mods { get; set; }
    public string Button { get; set; } = "x2";

    public static HotkeyBinding Key(uint vk, uint mods) => new() { Kind = "key", Vk = vk, Mods = mods };
    public static HotkeyBinding Mouse(string button) => new() { Kind = "mouse", Button = button };
}

public sealed class PinnedArea
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public bool Panel { get; set; }
    public string? Screen { get; set; }
    public int ScreenX { get; set; }
    public int ScreenY { get; set; }
    public int ScreenWidth { get; set; }
    public int ScreenHeight { get; set; }
    [JsonIgnore] public bool Paused { get; set; }
}

public sealed class ScreenRegion
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
}

public sealed class AppSettings
{
    public string SourceLang { get; set; } = Languages.AutoCode;
    public string TargetLang { get; set; } = Languages.ForCulture(Loc.SystemUiCulture().Name);
    public HotkeyBinding Hotkey { get; set; } = new();
    public HotkeyBinding PinHotkey { get; set; } = HotkeyBinding.Key(0x77, 0x0004);
    public string LiveDisplay { get; set; } = "overlay";
    public bool LiveFrameAlways { get; set; } = true;
    public List<PinnedArea> PinnedAreas { get; set; } = new();
    public HotkeyBinding CancelHotkey { get; set; } = HotkeyBinding.Key(0x1B, 0);
    public ScreenRegion? Region { get; set; }
    public bool Auto { get; set; }

    public string Provider { get; set; } = "mymemory";
    public bool FallbackToFree { get; set; } = true;
    public string MyMemoryEmail { get; set; } = "";
    public string AzureRegion { get; set; } = "";
    public string LibreUrl { get; set; } = "https://libretranslate.com";
    public string OllamaUrl { get; set; } = "http://localhost:11434";
    public string CustomUrl { get; set; } = "";
    public Dictionary<string, string> Models { get; set; } = new();

    public string OcrEngine { get; set; } = "builtin";
    public bool UpscaleSmallText { get; set; } = true;
    public bool EnhanceImage { get; set; } = true;

    public string UiLanguage { get; set; } = "system";
    public string Theme { get; set; } = "system";
    public OverlayStyle Overlay { get; set; } = new();
    public bool CloseToTray { get; set; } = true;
    public bool StartWithWindows { get; set; }
    public bool ShowTranslationInCapture { get; set; }
    public bool FirstRunDone { get; set; }
    public bool AutoUpdate { get; set; } = true;
    public string? SeenVersion { get; set; }
}

public static class SettingsStore
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string FilePath => Path.Combine(AppPaths.DataDir, "settings.json");

    public static AppSettings Current { get; private set; } = new();

    public static event Action? Changed;

    public static void Load()
    {
        try
        {
            if (File.Exists(FilePath))
                Current = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), Json) ?? new AppSettings();
            Normalize(Current);
        }
        catch (Exception e)
        {
            Log.Error("Чтение настроек", e);
            try
            {
                File.Copy(FilePath, Path.Combine(AppPaths.DataDir, "settings.bad.json"), overwrite: true);
            }
            catch
            {
            }
            Current = new AppSettings();
        }
    }

    private static void Normalize(AppSettings s)
    {
        var d = new AppSettings();
        if (string.IsNullOrWhiteSpace(s.SourceLang)) s.SourceLang = d.SourceLang;
        if (string.IsNullOrWhiteSpace(s.TargetLang)) s.TargetLang = d.TargetLang;
        if (s.Hotkey == null || (s.Hotkey.Kind != "key" && s.Hotkey.Kind != "mouse") || (s.Hotkey.Kind == "key" && s.Hotkey.Vk == 0))
            s.Hotkey = d.Hotkey;
        s.Hotkey.Button ??= d.Hotkey.Button;
        if (s.PinHotkey == null || (s.PinHotkey.Kind != "key" && s.PinHotkey.Kind != "mouse") || (s.PinHotkey.Kind == "key" && s.PinHotkey.Vk == 0))
            s.PinHotkey = d.PinHotkey;
        s.PinHotkey.Button ??= d.PinHotkey.Button;
        if (s.CancelHotkey == null || (s.CancelHotkey.Kind != "key" && s.CancelHotkey.Kind != "mouse") || (s.CancelHotkey.Kind == "key" && s.CancelHotkey.Vk == 0))
            s.CancelHotkey = d.CancelHotkey;
        s.CancelHotkey.Button ??= d.CancelHotkey.Button;
        static bool Same(HotkeyBinding a, HotkeyBinding b) =>
            a.Kind == b.Kind && (a.Kind == "mouse" ? a.Button == b.Button : a.Vk == b.Vk && a.Mods == b.Mods);
        if (Same(s.PinHotkey, s.Hotkey))
            s.PinHotkey = Same(s.Hotkey, d.PinHotkey) ? HotkeyBinding.Key(0x78, 0x0004) : d.PinHotkey;
        if (Same(s.CancelHotkey, s.Hotkey) || Same(s.CancelHotkey, s.PinHotkey)) s.CancelHotkey = d.CancelHotkey;
        if (s.LiveDisplay is not ("overlay" or "panel")) s.LiveDisplay = d.LiveDisplay;
        if (s.Region is { } r && (r.Width < 8 || r.Height < 8)) s.Region = null;
        s.Provider ??= d.Provider;
        s.MyMemoryEmail ??= "";
        s.AzureRegion ??= "";
        s.LibreUrl ??= d.LibreUrl;
        s.OllamaUrl ??= d.OllamaUrl;
        s.CustomUrl ??= "";
        s.Models ??= new();
        s.PinnedAreas = (s.PinnedAreas ?? new()).Where(a => a != null && a.Width >= 20 && a.Height >= 10).Take(16).ToList();
        s.UiLanguage ??= d.UiLanguage;
        s.Theme ??= d.Theme;
        s.Overlay ??= new OverlayStyle();
        var o = s.Overlay;
        o.MatchColors = false;
        o.Border = false;
        var od = new OverlayStyle();
        o.FontFamily = string.IsNullOrWhiteSpace(o.FontFamily) ? od.FontFamily : o.FontFamily;
        o.TextColor ??= od.TextColor;
        o.BackColor ??= od.BackColor;
        o.OutlineColor ??= od.OutlineColor;
        o.FontScale = double.IsFinite(o.FontScale) ? Math.Clamp(o.FontScale, 0.5, 3) : 1;
        o.BackOpacity = double.IsFinite(o.BackOpacity) ? Math.Clamp(o.BackOpacity, 0, 1) : od.BackOpacity;
        o.Outline = double.IsFinite(o.Outline) ? Math.Clamp(o.Outline, 0, 10) : 0;
        o.CornerRadius = double.IsFinite(o.CornerRadius) ? Math.Clamp(o.CornerRadius, 0, 40) : od.CornerRadius;
        if (s.Overlay.IsLegacyClassic)
            s.Overlay = new OverlayStyle { FontFamily = s.Overlay.FontFamily, Bold = s.Overlay.Bold, FontScale = s.Overlay.FontScale };
    }

    public static void Save()
    {
        try
        {
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(Current, Json));
            File.Move(tmp, FilePath, overwrite: true);
        }
        catch (Exception e)
        {
            Log.Error("Сохранение настроек", e);
        }
        Changed?.Invoke();
    }

    public static void Update(Action<AppSettings> change)
    {
        change(Current);
        Save();
    }
}
