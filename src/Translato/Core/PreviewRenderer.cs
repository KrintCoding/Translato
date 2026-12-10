using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Translato.Native;

namespace Translato.Core;

public static class PreviewRenderer
{
    public const int Width = 1200;
    public const int Height = 600;

    public sealed record Request(OverlayStyle Style, OverlayWindow.PreviewScene Scene, string Text)
    {
        public string Key { get; } = $"{Scene.Asset}|{Text}|{System.Text.Json.JsonSerializer.Serialize(Style)}";
    }

    private static readonly object Gate = new();
    private static (string Key, byte[] Pixels)? _result;
    private static (string Key, byte[] Pixels)? _original;

    public static Request Current()
    {
        var scene = OverlayWindow.PreviewFor(Loc.Current);
        return new Request(SettingsStore.Current.Overlay.Clone(), scene, Loc.T(scene.SampleKey));
    }

    public static (byte[] Original, byte[] Result) Render(Request r)
    {
        lock (Gate)
        {
            if (_original?.Key != r.Scene.Asset) _original = (r.Scene.Asset, Pixels(r, null));
            if (_result?.Key != r.Key) _result = (r.Key, Pixels(r, r.Text));
            return (_original.Value.Pixels, _result.Value.Pixels);
        }
    }

    public static IReadOnlyList<string> ImportFont(string path)
    {
        lock (Gate)
        {
            _result = null;
            return FontRegistry.Import(path);
        }
    }

    public static void Forget()
    {
        lock (Gate)
        {
            _result = null;
            _original = null;
        }
    }

    public static void Warm()
    {
        var request = Current();
        _ = Task.Run(() =>
        {
            try
            {
                _ = FontRegistry.Installed;
                Render(request);
            }
            catch (Exception e)
            {
                Log.Error("Предпросмотр", e);
            }
        });
    }

    private static byte[] Pixels(Request r, string? text)
    {
        using var bmp = OverlayWindow.RenderPreview(r.Style, Width, Height, r.Scene, text);
        var data = bmp.LockBits(new Rectangle(0, 0, Width, Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        try
        {
            var bytes = new byte[Width * Height * 4];
            for (int y = 0; y < Height; y++)
                Marshal.Copy(data.Scan0 + y * data.Stride, bytes, y * Width * 4, Width * 4);
            return bytes;
        }
        finally
        {
            bmp.UnlockBits(data);
        }
    }
}
