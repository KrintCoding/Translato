using Translato.Native;

namespace Translato.Core;

public readonly record struct Display(string Id, RECT Bounds, uint Dpi);

public static class Displays
{
    public static List<Display> All() =>
        Win32.Monitors().Select(m => new Display(m.Id, m.Bounds, Win32.DpiOfMonitor(m.Bounds))).ToList();

    public static PinnedArea Describe(RECT area, RECT monitor, bool panel, IReadOnlyList<Display> displays) => new()
    {
        X = area.Left, Y = area.Top, Width = area.Width, Height = area.Height, Panel = panel,
        Screen = displays.FirstOrDefault(d => Same(d.Bounds, monitor)).Id,
        ScreenX = monitor.Left, ScreenY = monitor.Top, ScreenWidth = monitor.Width, ScreenHeight = monitor.Height,
    };

    public static RECT? Place(PinnedArea area, IReadOnlyList<Display> displays)
    {
        var r = new RECT(area.X, area.Y, area.X + area.Width, area.Y + area.Height);
        if (area.ScreenWidth <= 0 || area.ScreenHeight <= 0)
            return displays.Any(d => Overlaps(r, d.Bounds)) ? r : null;

        var home = new RECT(area.ScreenX, area.ScreenY, area.ScreenX + area.ScreenWidth, area.ScreenY + area.ScreenHeight);
        var found = displays.Where(d => !string.IsNullOrEmpty(area.Screen) && d.Id == area.Screen)
            .Concat(displays.Where(d => Same(d.Bounds, home))).ToList();
        if (found.Count == 0) return null;

        var now = found[0].Bounds;
        if (now.Width == home.Width && now.Height == home.Height)
        {
            int dx = now.Left - home.Left, dy = now.Top - home.Top;
            return new RECT(r.Left + dx, r.Top + dy, r.Right + dx, r.Bottom + dy);
        }
        double kx = (double)now.Width / home.Width, ky = (double)now.Height / home.Height;
        int w = Math.Clamp((int)Math.Round(area.Width * kx), Math.Min(20, now.Width), now.Width);
        int h = Math.Clamp((int)Math.Round(area.Height * ky), Math.Min(10, now.Height), now.Height);
        int x = Math.Clamp(now.Left + (int)Math.Round((area.X - home.Left) * kx), now.Left, now.Right - w);
        int y = Math.Clamp(now.Top + (int)Math.Round((area.Y - home.Top) * ky), now.Top, now.Bottom - h);
        return new RECT(x, y, x + w, y + h);
    }

    public static bool Same(RECT a, RECT b) => a.Left == b.Left && a.Top == b.Top && a.Right == b.Right && a.Bottom == b.Bottom;

    private static bool Overlaps(RECT a, RECT b) => a.Left < b.Right && a.Right > b.Left && a.Top < b.Bottom && a.Bottom > b.Top;
}
