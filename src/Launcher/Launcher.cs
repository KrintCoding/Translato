using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

static class Launcher
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int MessageBoxW(IntPtr hwnd, string text, string caption, uint type);

    [STAThread]
    static int Main(string[] args)
    {
        string exe = Path.Combine(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app"), "Translato.exe");
        if (!File.Exists(exe))
        {
            MessageBoxW(IntPtr.Zero, "app\\Translato.exe was not found. Extract the whole archive and try again.", "Translato", 0x10);
            return 1;
        }
        var info = new ProcessStartInfo(exe, string.Join(" ", args.Select(Quote).ToArray()))
        {
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(exe)
        };
        Process.Start(info);
        return 0;
    }

    static string Quote(string arg)
    {
        if (arg.Length > 0 && arg.IndexOfAny(new[] { ' ', '\t', '"' }) < 0) return arg;
        return "\"" + arg.Replace("\"", "\\\"") + "\"";
    }
}
