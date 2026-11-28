using System.Drawing;
using System.Drawing.Text;

namespace Translato.Core;

public static class FontRegistry
{
    private static readonly object Gate = new();
    private static PrivateFontCollection? _private;
    private static readonly Dictionary<string, FontFamily> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static List<string>? _installed;

    public static string FontsDir
    {
        get
        {
            var dir = Path.Combine(AppPaths.DataDir, "Fonts");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    public static IReadOnlyList<string> Custom
    {
        get
        {
            lock (Gate)
            {
                EnsureLoaded();
                return _private!.Families.Select(f => f.Name).Distinct().OrderBy(n => n).ToList();
            }
        }
    }

    public static IReadOnlyList<string> Installed
    {
        get
        {
            lock (Gate)
            {
                if (_installed != null) return _installed;
                using var fonts = new InstalledFontCollection();
                var symbols = SymbolFonts();
                return _installed = fonts.Families.Select(f => f.Name)
                    .Where(n => !symbols.Contains(n) && !n.Contains("MDL2", StringComparison.OrdinalIgnoreCase) &&
                                !n.Contains("Icons", StringComparison.OrdinalIgnoreCase) && !n.Contains("Symbol", StringComparison.OrdinalIgnoreCase) &&
                                !n.Contains("Wingdings", StringComparison.OrdinalIgnoreCase) && !n.Contains("Webdings", StringComparison.OrdinalIgnoreCase) &&
                                !n.Contains("Emoji", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase).ToList();
            }
        }
    }

    public static FontFamily Get(string name)
    {
        lock (Gate)
        {
            EnsureLoaded();
            if (Cache.TryGetValue(name, out var cached)) return cached;
            var family = _private!.Families.FirstOrDefault(f => string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase));
            if (family == null)
            {
                try
                {
                    family = new FontFamily(name);
                }
                catch (ArgumentException)
                {
                    family = new FontFamily("Segoe UI");
                }
            }
            return Cache[name] = family;
        }
    }

    public static FontStyle SafeStyle(FontFamily family, FontStyle wanted)
    {
        if (family.IsStyleAvailable(wanted)) return wanted;
        foreach (var s in new[] { FontStyle.Regular, FontStyle.Bold, FontStyle.Italic, FontStyle.Bold | FontStyle.Italic })
            if (family.IsStyleAvailable(s)) return s;
        return wanted;
    }

    public static IReadOnlyList<string> Import(string path)
    {
        using (var probe = new PrivateFontCollection())
        {
            probe.AddFontFile(path);
            if (probe.Families.Length == 0) throw new InvalidOperationException(Loc.T("font.bad"));
        }
        var target = Path.Combine(FontsDir, Path.GetFileName(path));
        if (!string.Equals(Path.GetFullPath(path), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase))
            File.Copy(path, target, overwrite: true);
        lock (Gate)
        {
            _private = null;
            Cache.Clear();
            EnsureLoaded();
            using var one = new PrivateFontCollection();
            one.AddFontFile(target);
            return one.Families.Select(f => f.Name).ToList();
        }
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private struct LOGFONT
    {
        public int lfHeight, lfWidth, lfEscapement, lfOrientation, lfWeight;
        public byte lfItalic, lfUnderline, lfStrikeOut, lfCharSet, lfOutPrecision, lfClipPrecision, lfQuality, lfPitchAndFamily;
        [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValTStr, SizeConst = 32)]
        public string lfFaceName;
    }

    private delegate int EnumFontProc(ref LOGFONT lf, IntPtr tm, uint type, IntPtr param);

    [System.Runtime.InteropServices.DllImport("gdi32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern int EnumFontFamiliesExW(IntPtr hdc, ref LOGFONT lf, EnumFontProc proc, IntPtr param, uint flags);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr hwnd);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);

    private static HashSet<string> SymbolFonts()
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        IntPtr dc = GetDC(IntPtr.Zero);
        try
        {
            var lf = new LOGFONT { lfCharSet = 2, lfFaceName = "" };
            EnumFontProc proc = (ref LOGFONT f, IntPtr _, uint _, IntPtr _) =>
            {
                if (f.lfCharSet == 2) result.Add(f.lfFaceName);
                return 1;
            };
            EnumFontFamiliesExW(dc, ref lf, proc, IntPtr.Zero, 0);
            GC.KeepAlive(proc);
        }
        catch (Exception e)
        {
            Log.Error("Список шрифтов", e);
        }
        finally
        {
            ReleaseDC(IntPtr.Zero, dc);
        }
        return result;
    }

    private static void EnsureLoaded()
    {
        if (_private != null) return;
        _private = new PrivateFontCollection();
        try
        {
            foreach (var file in Directory.EnumerateFiles(FontsDir))
            {
                var ext = Path.GetExtension(file).ToLowerInvariant();
                if (ext is not (".ttf" or ".otf" or ".ttc")) continue;
                try
                {
                    _private.AddFontFile(file);
                }
                catch (Exception e)
                {
                    Log.Error($"Шрифт {Path.GetFileName(file)}", e);
                }
            }
        }
        catch (Exception e)
        {
            Log.Error("Свои шрифты", e);
        }
    }
}
