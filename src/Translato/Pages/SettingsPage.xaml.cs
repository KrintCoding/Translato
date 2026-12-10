using System.Diagnostics;
using System.Reflection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Translato.Core;
using Translato.Native;

namespace Translato.Pages;

public sealed partial class SettingsPage : Page
{
    private bool _loading = true;

    public SettingsPage()
    {
        InitializeComponent();
        var s = SettingsStore.Current;
        var languages = new List<UiLanguage> { new("system", Loc.T("set.language.system")) };
        languages.AddRange(Loc.Available);
        LanguageBox.ItemsSource = languages;
        LanguageBox.SelectedItem = languages.FirstOrDefault(l => l.Code == s.UiLanguage) ?? languages[0];

        ThemeBox.SelectedItem = ThemeBox.Items.OfType<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == s.Theme) ?? ThemeBox.Items[0];

        AutoUpdateToggle.IsOn = s.AutoUpdate && Updates.Supported;
        AutoUpdateToggle.IsEnabled = Updates.Supported;
        TrayToggle.IsOn = s.CloseToTray;
        ShowCaptureToggle.IsOn = s.ShowTranslationInCapture;
        var v = Assembly.GetExecutingAssembly().GetName().Version;
        AboutExpander.Description = Loc.F("set.version", v?.ToString(3));
        _loading = false;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        _loading = true;
        StartupToggle.IsOn = StartupRegistration.IsEnabled();
        _loading = false;
        if (!UpdateRing.IsActive) ShowUpdateState();
    }

    private void ShowUpdateState()
    {
        UpdateCard.Header = Loc.F("set.version", Assembly.GetExecutingAssembly().GetName().Version?.ToString(3));
        if (!Updates.Supported)
        {
            bool portable = !Updates.IsInstalled && !string.IsNullOrWhiteSpace(Updates.RepositoryUrl);
            UpdateCard.Description = Loc.T(portable ? "upd.portable" : "upd.unavailable");
            AutoUpdateCard.Description = Loc.T(portable ? "upd.portable.auto" : "upd.unavailable");
            if (portable) UpdateButton.Content = Loc.T("upd.openReleases");
            else UpdateButton.IsEnabled = false;
            return;
        }
        if (Updates.Pending is { } info)
        {
            UpdateCard.Description = Loc.F("upd.found", info.Version);
            UpdateButton.Content = Loc.T("upd.whatsnew");
            return;
        }
        UpdateCard.ClearValue(CommunityToolkit.WinUI.Controls.SettingsCard.DescriptionProperty);
        UpdateButton.Content = Loc.T("upd.check");
    }

    private async void Update_Click(object sender, RoutedEventArgs e)
    {
        if (!Updates.Supported)
        {
            var url = Updates.RepositoryUrl.TrimEnd('/') + "/releases/latest";
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            return;
        }
        if (Updates.Pending is { } pending)
        {
            await (App.MainWindow?.ShowUpdateAsync(pending) ?? Task.CompletedTask);
            return;
        }
        UpdateInfo? found = null;
        UpdateButton.IsEnabled = false;
        UpdateRing.Visibility = Visibility.Visible;
        UpdateRing.IsActive = true;
        try
        {
            UpdateCard.Description = Loc.T("upd.checking");
            found = await Updates.CheckAsync();
            UpdateCard.Description = found == null ? Loc.T("upd.latest") : Loc.F("upd.found", found.Version);
            if (found != null) UpdateButton.Content = Loc.T("upd.whatsnew");
        }
        catch (Exception ex)
        {
            Log.Error("Обновления", ex);
            UpdateCard.Description = Loc.F("upd.error", Translato.Translation.TranslationService.Describe(ex));
        }
        finally
        {
            UpdateRing.IsActive = false;
            UpdateRing.Visibility = Visibility.Collapsed;
            UpdateButton.IsEnabled = true;
        }
        if (found != null && App.MainWindow is { } window) await window.ShowUpdateAsync(found);
    }

    private void AutoUpdate_Toggled(object sender, RoutedEventArgs e)
    {
        if (!_loading) SettingsStore.Update(s => s.AutoUpdate = AutoUpdateToggle.IsOn);
    }

    private void Language_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || LanguageBox.SelectedItem is not UiLanguage lang) return;
        SettingsStore.Update(s => s.UiLanguage = lang.Code);
        Loc.Apply(lang.Code);
    }

    private void Theme_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || ThemeBox.SelectedItem is not ComboBoxItem item) return;
        SettingsStore.Update(s => s.Theme = (string)item.Tag);
        App.MainWindow?.ApplyTheme();
    }

    private void Startup_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        StartupRegistration.Apply(StartupToggle.IsOn);
    }

    private void Tray_Toggled(object sender, RoutedEventArgs e)
    {
        if (!_loading) SettingsStore.Update(s => s.CloseToTray = TrayToggle.IsOn);
    }

    private void ShowCapture_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        SettingsStore.Update(s => s.ShowTranslationInCapture = ShowCaptureToggle.IsOn);
        Win32.SetShowInCapture(ShowCaptureToggle.IsOn);
    }

    private void OpenLicenses_Click(object sender, RoutedEventArgs e)
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "licenses");
        Process.Start(new ProcessStartInfo(Explorer, $"\"{(Directory.Exists(dir) ? dir : AppContext.BaseDirectory)}\"") { UseShellExecute = true });
    }

    private void OpenData_Click(object sender, RoutedEventArgs e) =>
        Process.Start(new ProcessStartInfo(Explorer, $"\"{AppPaths.DataDir}\"") { UseShellExecute = true });

    private static string Explorer => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
}
