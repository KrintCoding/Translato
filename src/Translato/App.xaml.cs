using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Translato.Core;
using Translato.Native;
using Windows.UI.ViewManagement;

namespace Translato;

public partial class App : Application
{
    private static Mutex? _singleInstance;

    public static bool ClaimSingleInstance()
    {
        _singleInstance = new Mutex(true, @"Local\Translato.SingleInstance", out bool first);
        if (first) return true;
        var existing = Win32.FindWindowW(TrayIcon.ClassName, null);
        if (existing != IntPtr.Zero)
        {
            GetWindowThreadProcessId(existing, out uint pid);
            AllowSetForegroundWindow(pid);
            Win32.PostMessageW(existing, TrayIcon.ShowInstanceMessage, IntPtr.Zero, IntPtr.Zero);
        }
        return false;
    }
    private TrayIcon? _tray;
    private TrayMenuWindow? _trayMenu;
    private bool _creatingTrayMenu;

    public static MainWindow? MainWindow { get; private set; }

    public App()
    {
        InitializeComponent();
        UnhandledException += (_, e) =>
        {
            Log.Error("Необработанная ошибка", e.Exception);
            e.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex) Log.Error("Фатальная ошибка", ex);
        };
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Log.Error("Фоновая задача", e.Exception);
            e.SetObserved();
        };
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        DispatcherShutdownMode = DispatcherShutdownMode.OnExplicitShutdown;

        SettingsStore.Load();
        if (SettingsStore.Current.AutoUpdate && Updates.TryInstallDownloaded())
        {
            Exit();
            return;
        }
        StartupRegistration.RefreshPath();
        Win32.SetShowInCapture(SettingsStore.Current.ShowTranslationInCapture);
        Loc.Apply(SettingsStore.Current.UiLanguage);
        Loc.Changed += () =>
        {
            _trayMenu?.Close();
            _trayMenu = null;
            MainWindow?.ReloadTexts();
            AppController.Instance.SetReady();
        };
        var accent = new UISettings().GetColorValue(UIColorType.Accent);
        AppController.Instance.AccentColor = Win32.Rgb(accent.R, accent.G, accent.B);
        AppController.Instance.Start(DispatcherQueue.GetForCurrentThread());

        _tray = new TrayIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico"));
        _tray.OpenRequested += ShowMainWindow;
        _tray.MenuRequested += () =>
        {
            if (_trayMenu == null)
            {
                if (_creatingTrayMenu) return;
                _creatingTrayMenu = true;
                try
                {
                    var menu = new TrayMenuWindow();
                    menu.SelectRequested += AppController.Instance.SelectAndTranslate;
                    menu.FullScreenRequested += AppController.Instance.TranslateFullScreen;
                    menu.PinRequested += AppController.Instance.PinArea;
                    menu.ClearLiveRequested += AppController.Instance.ClearLiveAreas;
                    menu.OpenRequested += ShowMainWindow;
                    menu.ExitRequested += Quit;
                    _trayMenu = menu;
                }
                finally
                {
                    _creatingTrayMenu = false;
                }
            }
            _trayMenu.ShowAtCursor();
        };

        _ = CheckUpdatesQuietlyAsync();

        bool startInTray = Environment.GetCommandLineArgs().Any(a => a.Equals("--tray", StringComparison.OrdinalIgnoreCase));
        if (!startInTray) ShowMainWindow();
    }

    private bool _creatingMainWindow;

    public void ShowMainWindow()
    {
        if (MainWindow == null)
        {
            if (_creatingMainWindow) return;
            _creatingMainWindow = true;
            try
            {
                MainWindow = new MainWindow();
            }
            finally
            {
                _creatingMainWindow = false;
            }
        }
        MainWindow.BringToFront();
    }

    public static new App Current => (App)Application.Current;

    private async Task CheckUpdatesQuietlyAsync()
    {
        await Task.Delay(TimeSpan.FromSeconds(20));
        while (true)
        {
            try
            {
                if (await Updates.CheckAsync() is { } info && SettingsStore.Current.AutoUpdate && Updates.DownloadedVersion != info.Version)
                {
                    if (Updates.IsPerMachine)
                    {
                        _tray?.ShowBalloon(Loc.T("upd.title"), Loc.F("upd.found", info.Version));
                    }
                    else
                    {
                        await Updates.DownloadForNextStartAsync(info);
                        _tray?.ShowBalloon(Loc.T("upd.ready.title"), Loc.F("upd.ready.text", info.Version));
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error("Проверка обновлений", e);
            }
            await Task.Delay(TimeSpan.FromHours(12));
        }
    }

    public void OnHiddenToTray()
    {
        if (SettingsStore.Current.FirstRunDone) return;
        SettingsStore.Update(s => s.FirstRunDone = true);
        _tray?.ShowBalloon(Loc.T("tray.balloon.title"), Loc.F("tray.balloon.text", AppController.Instance.HotkeyName));
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(uint pid);

    public void Quit()
    {
        ReleaseResources();
        MainWindow?.CloseForReal();
        Exit();
    }

    public void ReleaseResources()
    {
        AppController.Instance.Shutdown();
        _trayMenu?.Close();
        _trayMenu = null;
        _tray?.Dispose();
        _tray = null;
    }
}
