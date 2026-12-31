using System.Runtime.InteropServices;

namespace Translato.Native;

public static class ClipboardText
{
    private const uint CF_UNICODETEXT = 13, GMEM_MOVEABLE = 2;

    public static async Task<bool> SetAsync(IntPtr owner, string text)
    {
        for (int attempt = 0; attempt < 10; attempt++)
        {
            if (attempt > 0) await Task.Delay(30);
            if (!OpenClipboard(owner)) continue;
            try
            {
                return EmptyClipboard() && Put(text);
            }
            finally
            {
                CloseClipboard();
            }
        }
        return false;
    }

    private static bool Put(string text)
    {
        var chars = (text + "\0").ToCharArray();
        IntPtr memory = GlobalAlloc(GMEM_MOVEABLE, (nuint)(chars.Length * sizeof(char)));
        if (memory == IntPtr.Zero) return false;
        IntPtr target = GlobalLock(memory);
        if (target != IntPtr.Zero)
        {
            Marshal.Copy(chars, 0, target, chars.Length);
            GlobalUnlock(memory);
            if (SetClipboardData(CF_UNICODETEXT, memory) != IntPtr.Zero) return true;
        }
        GlobalFree(memory);
        return false;
    }

    [DllImport("user32.dll")] private static extern bool OpenClipboard(IntPtr owner);
    [DllImport("user32.dll")] private static extern bool EmptyClipboard();
    [DllImport("user32.dll")] private static extern bool CloseClipboard();
    [DllImport("user32.dll")] private static extern IntPtr SetClipboardData(uint format, IntPtr memory);
    [DllImport("kernel32.dll")] private static extern IntPtr GlobalAlloc(uint flags, nuint bytes);
    [DllImport("kernel32.dll")] private static extern IntPtr GlobalLock(IntPtr memory);
    [DllImport("kernel32.dll")] private static extern bool GlobalUnlock(IntPtr memory);
    [DllImport("kernel32.dll")] private static extern IntPtr GlobalFree(IntPtr memory);
}
