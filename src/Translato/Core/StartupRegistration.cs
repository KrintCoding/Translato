using Microsoft.Win32;

namespace Translato.Core;

public static class StartupRegistration
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Name = Edition.Name;

    private static string Command => $"\"{Environment.ProcessPath}\" --tray";

    public static bool IsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(Name) is string;
        }
        catch
        {
            return false;
        }
    }

    public static void Apply(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true) ?? Registry.CurrentUser.CreateSubKey(RunKey);
            if (enabled)
                key.SetValue(Name, Command);
            else
                key.DeleteValue(Name, throwOnMissingValue: false);
        }
        catch (Exception e)
        {
            Log.Error("Автозапуск", e);
        }
    }

    public static void RefreshPath()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
            if (key?.GetValue(Name) is string current && !string.Equals(current, Command, StringComparison.OrdinalIgnoreCase))
            {
                var oldExe = current.Trim().StartsWith('"') ? current.Trim().Split('"')[1] : current.Split(' ')[0];
                if (!File.Exists(oldExe)) key.SetValue(Name, Command);
            }
        }
        catch (Exception e)
        {
            Log.Error("Автозапуск", e);
        }
    }
}
