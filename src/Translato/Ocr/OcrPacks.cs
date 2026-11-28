using System.ComponentModel;
using System.Diagnostics;
using Translato.Core;
using Windows.Media.Ocr;
using WinLanguage = Windows.Globalization.Language;

namespace Translato.Ocr;

public static class OcrPacks
{
    public enum Result { Done, Cancelled, Failed }

    private static readonly string[] Tags =
    [
        "ar-SA", "bg-BG", "bs-LATN-BA", "cs-CZ", "da-DK", "de-DE", "el-GR", "en-US", "es-ES", "fi-FI", "fr-FR",
        "hr-HR", "hu-HU", "it-IT", "ja-JP", "ko-KR", "nb-NO", "nl-NL", "pl-PL", "pt-BR", "ro-RO", "ru-RU",
        "sk-SK", "sl-SI", "sr-CYRL-RS", "sr-LATN-RS", "sv-SE", "tr-TR", "zh-CN", "zh-TW",
    ];

    public static List<OcrPackItem> Available()
    {
        var installed = OcrEngine.AvailableRecognizerLanguages.Select(l => Key(l.LanguageTag)).ToHashSet();
        return Tags.Where(t => !installed.Contains(Key(t)))
            .Select(t => new OcrPackItem(t, NameOf(t)))
            .OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public static string? TagFor(string code)
    {
        var primary = Languages.Primary(code);
        if (primary == "zh") return code.EndsWith("TW", StringComparison.OrdinalIgnoreCase) ? "zh-TW" : "zh-CN";
        if (primary == "sr") return "sr-CYRL-RS";
        return Tags.FirstOrDefault(t => string.Equals(t.Split('-')[0], primary, StringComparison.OrdinalIgnoreCase));
    }

    public static string NameOf(string tag)
    {
        try
        {
            var name = new WinLanguage(tag).NativeName;
            return name.Length > 0 ? char.ToUpper(name[0]) + name[1..] : tag;
        }
        catch
        {
            return tag;
        }
    }

    private static readonly string[] AllTags =
    [
        .. Tags, "en-GB", "es-MX", "fr-CA", "pt-PT", "zh-HK",
    ];

    public static string? PackOf(string installedTag) =>
        AllTags.FirstOrDefault(t => string.Equals(t, installedTag, StringComparison.OrdinalIgnoreCase))
        ?? AllTags.FirstOrDefault(t => Key(t) == Key(installedTag));

    public static Task<Result> InstallAsync(string tag) =>
        Tags.Contains(tag) ? RunDismAsync("/Add-Capability", tag) : Task.FromResult(Result.Failed);

    public static Task<Result> RemoveAsync(string tag) =>
        AllTags.Contains(tag) ? RunDismAsync("/Remove-Capability", tag) : Task.FromResult(Result.Failed);

    private static async Task<Result> RunDismAsync(string action, string tag)
    {
        var dism = Path.Combine(Environment.SystemDirectory, "dism.exe");
        var psi = new ProcessStartInfo(dism, $"/Online {action} /CapabilityName:Language.OCR~~~{tag}~0.0.1.0 /NoRestart /Quiet")
        {
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden,
        };
        try
        {
            using var p = Process.Start(psi);
            if (p == null) return Result.Failed;
            await p.WaitForExitAsync();
            if (p.ExitCode is not (0 or 3010))
            {
                Log.Write($"Пакет распознавания {tag} ({action}): DISM завершился с кодом {p.ExitCode}");
                return Result.Failed;
            }
            WindowsOcr.LanguagesChanged();
            return Result.Done;
        }
        catch (Win32Exception e) when (e.NativeErrorCode == 1223)
        {
            return Result.Cancelled;
        }
        catch (Exception e)
        {
            Log.Error($"Пакет распознавания ({action})", e);
            return Result.Failed;
        }
    }

    private static string Key(string tag)
    {
        var primary = tag.Split('-')[0].ToLowerInvariant();
        if (primary is not ("zh" or "sr")) return primary;
        string script = "";
        try { script = new WinLanguage(tag).Script; } catch { }
        if (string.IsNullOrEmpty(script))
            script = primary == "zh"
                ? (tag.EndsWith("TW", StringComparison.OrdinalIgnoreCase) || tag.EndsWith("HK", StringComparison.OrdinalIgnoreCase) ? "Hant" : "Hans")
                : (tag.Contains("LATN", StringComparison.OrdinalIgnoreCase) ? "Latn" : "Cyrl");
        return primary + "-" + script.ToLowerInvariant();
    }
}

public sealed record OcrPackItem(string Tag, string Name)
{
    public override string ToString() => Name;
}
