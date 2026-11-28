namespace Translato.Core;

public static class Log
{
    private static readonly object Gate = new();
    private static string _last = "";
    private static DateTime _lastAt;
    private static int _repeats;

    public static string FilePath => Path.Combine(AppPaths.DataDir, "error.log");

    public static void Error(string where, Exception e) => Write($"{where}: {e}");

    public static void Write(string text)
    {
        try
        {
            lock (Gate)
            {
                var now = DateTime.Now;
                if (text == _last && now - _lastAt < TimeSpan.FromMinutes(5))
                {
                    _repeats++;
                    return;
                }
                var path = FilePath;
                if (File.Exists(path) && new FileInfo(path).Length > 512 * 1024)
                    File.Move(path, Path.Combine(AppPaths.DataDir, "error.old.log"), true);
                var prefix = _repeats > 0 ? $"(previous message repeated {_repeats} more times){Environment.NewLine}" : "";
                File.AppendAllText(path, $"{prefix}[{now:yyyy-MM-dd HH:mm:ss}] {Secrets.Redact(text)}{Environment.NewLine}");
                _last = text;
                _lastAt = now;
                _repeats = 0;
            }
        }
        catch
        {
        }
    }
}

public static class AppPaths
{
    private static string? _dataDir;

    public static string DataDir
    {
        get
        {
            if (_dataDir != null) return _dataDir;
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Translato");
            Directory.CreateDirectory(dir);
            try
            {
                var old = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Translato", "settings.json");
                var now = Path.Combine(dir, "settings.json");
                if (File.Exists(old) && !File.Exists(now)) File.Copy(old, now);
            }
            catch
            {
            }
            return _dataDir = dir;
        }
    }

    public static string ExeDir => AppContext.BaseDirectory;
}
