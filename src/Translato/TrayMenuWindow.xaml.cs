using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Translato.Core;
using Translato.Native;
using Windows.Graphics;
using WinRT.Interop;

namespace Translato;

public sealed partial class TrayMenuWindow : Window
{
    private const int WidthDip = 280;
    private static int HeightDip(int items) => 4 + 32 * items + 2 * items + 5 + 4;
    private readonly IntPtr _hwnd;

    public event Action? SelectRequested;
    public event Action? FullScreenRequested;
    public event Action? PinRequested;
    public event Action? ClearLiveRequested;
    public event Action? OpenRequested;
    public event Action? ExitRequested;

    public TrayMenuWindow()
    {
        InitializeComponent();
        _hwnd = WindowNative.GetWindowHandle(this);

        var presenter = OverlappedPresenter.CreateForContextMenu();
        presenter.IsAlwaysOnTop = true;
        AppWindow.SetPresenter(presenter);
        AppWindow.IsShownInSwitchers = false;

        int round = 2;
        Win32.DwmSetWindowAttribute(_hwnd, 33, ref round, sizeof(int));
        Win32.ExcludeFromCapture(_hwnd, false);

        Activated += (_, e) =>
        {
            if (e.WindowActivationState == WindowActivationState.Deactivated) AppWindow.Hide();
        };
        Root.KeyDown += (_, e) =>
        {
            if (e.Key == Windows.System.VirtualKey.Escape) AppWindow.Hide();
        };
    }

    public void ShowAtCursor()
    {
        Root.RequestedTheme = SettingsStore.Current.Theme switch
        {
            "light" => ElementTheme.Light,
            "dark" => ElementTheme.Dark,
            _ => ElementTheme.Default,
        };
        HotkeyText.Text = AppController.Instance.HotkeyShortName;
        PinHotkeyText.Text = InputHook.Describe(SettingsStore.Current.PinHotkey, shortName: true);
        bool hasLive = AppController.Instance.LiveCount > 0;
        ClearLiveItem.Visibility = hasLive ? Visibility.Visible : Visibility.Collapsed;
        int items = hasLive ? 6 : 5;

        Win32.GetCursorPos(out var pt);
        var area = DisplayArea.GetFromPoint(new PointInt32(pt.X, pt.Y), DisplayAreaFallback.Nearest).WorkArea;
        double scale = Win32.DpiOfMonitor(new RECT(pt.X, pt.Y, pt.X + 1, pt.Y + 1)) / 96.0;
        int w = (int)(WidthDip * scale), h = (int)(HeightDip(items) * scale);
        int x = Math.Clamp(pt.X - w / 2, area.X, area.X + area.Width - w);
        int y = pt.Y - h - (int)(8 * scale);
        if (y < area.Y) y = pt.Y + (int)(8 * scale);
        y = Math.Clamp(y, area.Y, area.Y + area.Height - h);

        AppWindow.MoveAndResize(new RectInt32(x, y, w, h));
        AppWindow.Show();
        Activate();
        Win32.SetForegroundWindow(_hwnd);
    }

    private async void Run(Action? action)
    {
        AppWindow.Hide();
        await Task.Delay(150);
        action?.Invoke();
    }

    private void Select_Click(object sender, RoutedEventArgs e) => Run(SelectRequested);
    private void FullScreen_Click(object sender, RoutedEventArgs e) => Run(FullScreenRequested);
    private void Pin_Click(object sender, RoutedEventArgs e) => Run(PinRequested);
    private void ClearLive_Click(object sender, RoutedEventArgs e) => Run(ClearLiveRequested);
    private void Open_Click(object sender, RoutedEventArgs e) => Run(OpenRequested);
    private void Exit_Click(object sender, RoutedEventArgs e) => Run(ExitRequested);
}
