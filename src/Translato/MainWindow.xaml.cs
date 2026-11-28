using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Translato.Core;
using Translato.Native;
using Translato.Pages;
using Windows.Graphics;
using WinRT.Interop;

namespace Translato;

public sealed partial class MainWindow : Window
{
    private bool _reallyClosing;

    public IntPtr Hwnd { get; }

    public MainWindow()
    {
        InitializeComponent();
        Hwnd = WindowNative.GetWindowHandle(this);

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico"));
        AppWindow.Title = "Translato";

        double scale = Win32.GetDpiForWindow(Hwnd) / 96.0;
        AppWindow.Resize(new SizeInt32((int)(1040 * scale), (int)(760 * scale)));
        if (AppWindow.Presenter is OverlappedPresenter p)
        {
            p.PreferredMinimumWidth = (int)(560 * scale);
            p.PreferredMinimumHeight = (int)(480 * scale);
        }
        CenterOnScreen();

        AppWindow.Closing += (_, e) =>
        {
            if (_reallyClosing) return;
            if (SettingsStore.Current.CloseToTray)
            {
                e.Cancel = true;
                AppWindow.Hide();
                App.Current.OnHiddenToTray();
            }
            else
            {
                e.Cancel = true;
                App.Current.Quit();
            }
        };

        Activated += (_, e) =>
        {
            if (e.WindowActivationState == WindowActivationState.Deactivated && AppController.Instance.IsRebinding)
                AppController.Instance.CancelRebind();
        };

        ApplyTheme();
        RootGrid.ActualThemeChanged += (_, _) => ApplyCaptionColors();
        ApplyCaptureExclusion();
        RootGrid.AddHandler(UIElement.PointerPressedEvent,
            new Microsoft.UI.Xaml.Input.PointerEventHandler(ReleaseTextFocus), handledEventsToo: true);
        NavFrame.Navigated += (_, e) =>
        {
            if (e.Content is FrameworkElement page) page.Loaded += (_, _) => LocalizeToggles(page);
        };
        NavView.SelectedItem = NavView.MenuItems[0];
    }

    private void ReleaseTextFocus(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
    {
        for (var o = e.OriginalSource as DependencyObject; o != null; o = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(o))
        {
            if (o is CommunityToolkit.WinUI.Controls.SettingsCard { IsClickEnabled: false }) continue;
            if (o is TextBox or PasswordBox or ComboBox or Microsoft.UI.Xaml.Controls.Primitives.ButtonBase or Slider or ToggleSwitch)
                return;
        }
        if (Microsoft.UI.Xaml.Input.FocusManager.GetFocusedElement(RootGrid.XamlRoot) is TextBox or PasswordBox)
        {
            DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, ReleaseFocus);
        }
    }

    public void ReleaseFocus()
    {
        if (!FocusSink.Focus(FocusState.Programmatic)) Log.Write("ReleaseFocus: фокус не принят");
    }

    private static void LocalizeToggles(DependencyObject root)
    {
        int n = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < n; i++)
        {
            var child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(root, i);
            if (child is ToggleSwitch t)
            {
                t.OnContent = Loc.T("common.on");
                t.OffContent = Loc.T("common.off");
            }
            LocalizeToggles(child);
        }
    }

    public void ReloadTexts()
    {
        foreach (var item in NavView.MenuItems.Concat(NavView.FooterMenuItems).OfType<NavigationViewItem>())
            if (item.Tag is string tag) item.Content = Loc.T("nav." + tag);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(PaneToggleButton, Loc.T("nav.menu"));
        ToolTipService.SetToolTip(PaneToggleButton, Loc.T("nav.menu"));
        if (NavFrame.CurrentSourcePageType is { } page)
        {
            NavFrame.Navigate(page);
            NavFrame.BackStack.Clear();
        }
    }

    private void CenterOnScreen()
    {
        var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
        AppWindow.Move(new PointInt32(area.X + (area.Width - AppWindow.Size.Width) / 2, area.Y + (area.Height - AppWindow.Size.Height) / 2));
    }

    public void BringToFront()
    {
        AppWindow.Show();
        if (AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } p) p.Restore();
        Activate();
        Win32.SetForegroundWindow(Hwnd);
    }

    public async Task MinimizeAsync()
    {
        if (AppWindow.Presenter is OverlappedPresenter p)
        {
            p.Minimize();
            await Task.Delay(280);
        }
    }

    public void CloseForReal()
    {
        _reallyClosing = true;
        Close();
    }

    public void Navigate(string tag)
    {
        foreach (var item in NavView.MenuItems.Concat(NavView.FooterMenuItems).OfType<NavigationViewItem>())
        {
            if ((string)item.Tag == tag)
            {
                NavView.SelectedItem = item;
                return;
            }
        }
    }

    public void ApplyTheme()
    {
        RootGrid.RequestedTheme = SettingsStore.Current.Theme switch
        {
            "light" => ElementTheme.Light,
            "dark" => ElementTheme.Dark,
            _ => ElementTheme.Default,
        };
        ApplyCaptionColors();
    }

    private void ApplyCaptionColors()
    {
        static Windows.UI.Color C(byte a, byte v) => Windows.UI.Color.FromArgb(a, v, v, v);
        bool dark = RootGrid.ActualTheme == ElementTheme.Dark;
        byte fg = dark ? (byte)0xFF : (byte)0x00;
        var tb = AppWindow.TitleBar;
        tb.ButtonBackgroundColor = Colors.Transparent;
        tb.ButtonInactiveBackgroundColor = Colors.Transparent;
        tb.ButtonForegroundColor = C(0xFF, fg);
        tb.ButtonInactiveForegroundColor = C(dark ? (byte)0x5D : (byte)0x72, fg);
        tb.ButtonHoverForegroundColor = C(0xFF, fg);
        tb.ButtonHoverBackgroundColor = C(dark ? (byte)0x0F : (byte)0x09, fg);
        tb.ButtonPressedForegroundColor = C(dark ? (byte)0xC5 : (byte)0x9E, fg);
        tb.ButtonPressedBackgroundColor = C(dark ? (byte)0x0A : (byte)0x06, fg);
    }

    public void ApplyCaptureExclusion() => Win32.ExcludeFromCapture(Hwnd, SettingsStore.Current.HideFromCapture);

    private void PaneToggle_Click(object sender, RoutedEventArgs e) => NavView.IsPaneOpen = !NavView.IsPaneOpen;

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.IsSettingsSelected)
        {
            NavFrame.Navigate(typeof(SettingsPage));
            return;
        }
        if (args.SelectedItem is NavigationViewItem item)
        {
            NavFrame.Navigate((string)item.Tag switch
            {
                "translation" => typeof(TranslationPage),
            "appearance" => typeof(AppearancePage),
                "ocr" => typeof(OcrPage),
                "hotkeys" => typeof(HotkeysPage),
                "settings" => typeof(SettingsPage),
                _ => typeof(HomePage),
            });
        }
    }
}
