using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Translato.Core;
using Translato.Ocr;
using Translato.Translation;

namespace Translato.Pages;

public sealed partial class HomePage : Page
{
    private static AppController C => AppController.Instance;
    private bool _loading;
    private readonly List<Language> _sources;

    public HomePage()
    {
        InitializeComponent();
        _sources = [Languages.Auto, .. Languages.All];
        SourceBox.ItemsSource = _sources;
        TargetBox.ItemsSource = Languages.All;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        C.StatusChanged += OnStatus;
        C.HotkeyChanged += OnHotkey;
        C.RegionChanged += OnRegion;
        C.LiveChanged += OnLive;
        Refresh();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        C.StatusChanged -= OnStatus;
        C.HotkeyChanged -= OnHotkey;
        C.RegionChanged -= OnRegion;
        C.LiveChanged -= OnLive;
    }

    private void Refresh()
    {
        _loading = true;
        var s = SettingsStore.Current;
        SourceBox.SelectedItem = _sources.FirstOrDefault(l => string.Equals(l.Code, s.SourceLang, StringComparison.OrdinalIgnoreCase)) ?? _sources[0];
        TargetBox.SelectedItem = Languages.Get(s.TargetLang);
        _loading = false;
        ShowStatus(C.Status);
        ShowHotkey();
        ShowRegion();
        ShowLive();
        var p = ProviderCatalog.Get(s.Provider);
        ProviderCard.Description = p.Name;
    }

    private void OnStatus(StatusInfo st) => DispatcherQueue.TryEnqueue(() => ShowStatus(st));

    private void ShowStatus(StatusInfo st)
    {
        StatusBar.Severity = st.Kind switch
        {
            StatusKind.Success => InfoBarSeverity.Success,
            StatusKind.Warning => InfoBarSeverity.Warning,
            StatusKind.Error => InfoBarSeverity.Error,
            _ => InfoBarSeverity.Informational,
        };
        StatusBar.Title = st.Title;
        StatusBar.Message = st.Message;
    }

    private void OnHotkey() => DispatcherQueue.TryEnqueue(ShowHotkey);

    private void ShowHotkey() => HotkeyChip.Text = C.HotkeyShortName;

    private void OnLive() => DispatcherQueue.TryEnqueue(() => ShowLive());

    private void ShowLive()
    {
        int n = C.LiveCount;
        LiveDesc.Text = n == 0
            ? Loc.F("home.live.desc", C.PinHotkeyName)
            : Loc.F("home.live.count", n, C.PinHotkeyName);
        ClearLiveButton.Visibility = n > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnRegion() => DispatcherQueue.TryEnqueue(() => ShowRegion());

    private void ShowRegion()
    {
        var r = SettingsStore.Current.Region;
        RegionCard.Description = r == null
            ? Loc.T("home.region.none")
            : Loc.F("home.region.size", r.Width, r.Height);
        ForgetButton.IsEnabled = r != null;
    }

    private async void Select_Click(object sender, RoutedEventArgs e)
    {
        await (App.MainWindow?.MinimizeAsync() ?? Task.CompletedTask);
        C.SelectAndTranslate();
    }
    private void Forget_Click(object sender, RoutedEventArgs e) => C.ResetRegion();
    private void Provider_Click(object sender, RoutedEventArgs e) => App.MainWindow?.Navigate("translation");

    private async void Pin_Click(object sender, RoutedEventArgs e)
    {
        await (App.MainWindow?.MinimizeAsync() ?? Task.CompletedTask);
        C.PinArea();
    }

    private void ClearLive_Click(object sender, RoutedEventArgs e) => C.ClearLiveAreas();

    private void Source_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || SourceBox.SelectedItem is not Language l) return;
        SettingsStore.Update(s => s.SourceLang = l.Code);
        C.LanguagesChanged();
        if (!Languages.IsAuto(l.Code) && !ScreenOcr.IsAvailable(l.Code))
            C.SetStatus(StatusKind.Warning, Loc.T("status.noOcr"), Loc.F("status.noOcr.msg", l.NativeName));
        else C.SetReady();
    }

    private void Target_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || TargetBox.SelectedItem is not Language l) return;
        SettingsStore.Update(s => s.TargetLang = l.Code);
        C.LanguagesChanged();
    }

    private void Swap_Click(object sender, RoutedEventArgs e)
    {
        var s = SettingsStore.Current;
        var oldSource = Languages.IsAuto(s.SourceLang) ? C.LastDetectedLanguage ?? "en" : s.SourceLang;
        if (oldSource == s.TargetLang) return;
        SettingsStore.Update(x => (x.SourceLang, x.TargetLang) = (s.TargetLang, oldSource));
        C.LanguagesChanged();
        Refresh();
        if (!ScreenOcr.IsAvailable(SettingsStore.Current.SourceLang))
            C.SetStatus(StatusKind.Warning, Loc.T("status.noOcr"),
                Loc.F("status.noOcr.msg", Languages.Get(SettingsStore.Current.SourceLang).NativeName));
    }
}
