using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Translato.Core;
using Translato.Ocr;

namespace Translato.Pages;

public sealed partial class OcrPage : Page
{
    private bool _loading = true;

    public OcrPage()
    {
        InitializeComponent();
        UpscaleToggle.IsOn = SettingsStore.Current.UpscaleSmallText;
        EnhanceToggle.IsOn = SettingsStore.Current.EnhanceImage;
        var builtinItem = EngineBox.Items.OfType<ComboBoxItem>().First(i => (string)i.Tag == "builtin");
        builtinItem.IsEnabled = RapidEngine.IsInstalled;
        var engine = ScreenOcr.UseBuiltin ? "builtin" : "windows";
        EngineBox.SelectedItem = EngineBox.Items.OfType<ComboBoxItem>().First(i => (string)i.Tag == engine);
        _loading = false;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        if (!_installing) InstallBar.IsOpen = false;
        Refresh();
    }

    private void Engine_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || EngineBox.SelectedItem is not ComboBoxItem { Tag: string engine }) return;
        SettingsStore.Update(s => s.OcrEngine = engine);
        if (ScreenOcr.UseBuiltin)
        {
            var model = RapidEngine.ModelFor(SettingsStore.Current.SourceLang) ?? RapidEngine.Model.Multi;
            _ = Task.Run(() => RapidEngine.Preload(model));
        }
        Refresh();
    }

    private void Refresh()
    {
        bool builtin = ScreenOcr.UseBuiltin;
        EngineCard.Description = Loc.T(builtin ? "ocr.engine.builtin.desc" : "ocr.engine.windows.desc");
        WindowsSection.Visibility = builtin ? Visibility.Collapsed : Visibility.Visible;
        BuiltinSection.Visibility = builtin ? Visibility.Visible : Visibility.Collapsed;
        if (builtin && BuiltinExpander.ItemsSource == null)
        {
            var list = Languages.All.Where(l => RapidEngine.IsListed(l.Code))
                .Select(l => new BuiltinLanguageItem(l.NativeName, l.Code)).ToList();
            BuiltinExpander.ItemsSource = list;
            BuiltinCount.Text = Loc.F("ocr.builtin.count", list.Count);
        }

        if (!builtin) RefreshWindowsLanguages();

        var src = Languages.Get(SettingsStore.Current.SourceLang);
        bool auto = Languages.IsAuto(src.Code);
        bool ok = ScreenOcr.IsAvailable(src.Code);
        var similar = !builtin && ok && !auto && !WindowsOcr.IsAvailable(src.Code) ? WindowsOcr.FindSimilar(src.Code) : null;
        bool show = !ok || similar != null;
        _missingTag = !show ? null : auto ? OcrPacks.TagFor("en") : OcrPacks.TagFor(src.Code);
        MissingBar.IsOpen = show;
        MissingBar.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        MissingInstall.Visibility = _missingTag != null ? Visibility.Visible : Visibility.Collapsed;
        MissingBar.Severity = similar != null ? InfoBarSeverity.Informational : InfoBarSeverity.Warning;
        MissingBar.Title = Loc.T(similar != null ? "ocr.similar.title" : "ocr.missing.title");
        if (similar != null)
            MissingBar.Message = Loc.F("ocr.similar.msg", src.NativeName, OcrPacks.NameOf(similar.LanguageTag)) +
                                 (_missingTag != null ? " " + Loc.T("ocr.similar.install") : "");
        else if (!ok)
        {
            if (auto) MissingBar.Message = Loc.T("err.noOcr");
            else if (_missingTag != null)
                MissingBar.Message = Loc.F(builtin ? "ocr.builtin.unsupported" : "ocr.missing.msg", src.NativeName);
            else MissingBar.Message = Loc.F("ocr.noPack.msg", src.NativeName);
        }
        AddCombo.SelectedItem = (AddCombo.ItemsSource as List<OcrPackItem>)?.FirstOrDefault(p => p.Tag == _missingTag);
        InstallButton.IsEnabled = !_installing && AddCombo.SelectedItem != null;
    }

    private void RefreshWindowsLanguages()
    {
        var langs = WindowsOcr.InstalledLanguages;
        bool canRemove = langs.Count > 1 && !_installing;
        var installed = langs.Select(l =>
        {
            var pack = OcrPacks.PackOf(l.LanguageTag);
            return new OcrLanguageItem(char.ToUpper(l.NativeName[0]) + l.NativeName[1..], l.LanguageTag, pack ?? "",
                canRemove && pack != null, langs.Count > 1 ? null : Loc.T("ocr.remove.last"));
        }).ToList();
        LanguagesExpander.ItemsSource = installed;
        LanguagesCount.Text = installed.Count == 0
            ? Loc.T("ocr.languages.none")
            : Loc.F("ocr.languages.count", installed.Count);

        var packs = OcrPacks.Available();
        AddCombo.ItemsSource = packs;
        AddCard.Visibility = packs.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private string? _missingTag;
    private static bool _installing;

    private void AddCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
        InstallButton.IsEnabled = !_installing && AddCombo.SelectedItem != null;

    private async void Install_Click(object sender, RoutedEventArgs e)
    {
        if (AddCombo.SelectedItem is OcrPackItem item) await InstallAsync(item.Tag);
    }

    private async void MissingInstall_Click(object sender, RoutedEventArgs e)
    {
        if (_missingTag != null) await InstallAsync(_missingTag);
    }

    private Task InstallAsync(string tag) => RunAsync(tag, remove: false);

    private async void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string pack } || pack.Length == 0 || _installing) return;
        var name = OcrPacks.NameOf(pack);
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = Loc.F("ocr.remove.title", name),
            Content = Loc.T("ocr.remove.text"),
            PrimaryButtonText = Loc.T("common.delete"),
            CloseButtonText = Loc.T("common.cancel"),
            DefaultButton = ContentDialogButton.Close,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        await RunAsync(pack, remove: true);
    }

    private async Task RunAsync(string tag, bool remove)
    {
        if (_installing) return;
        _installing = true;
        var name = OcrPacks.NameOf(tag);
        AddCombo.IsEnabled = false;
        MissingInstall.IsEnabled = false;
        InstallRing.IsActive = true;
        InstallRing.Visibility = Visibility.Visible;
        Refresh();
        ShowInstallBar(InfoBarSeverity.Informational, Loc.F(remove ? "ocr.removing" : "ocr.installing", name), withSettings: false);
        var result = remove ? await OcrPacks.RemoveAsync(tag) : await OcrPacks.InstallAsync(tag);
        _installing = false;
        InstallRing.IsActive = false;
        InstallRing.Visibility = Visibility.Collapsed;
        AddCombo.IsEnabled = true;
        MissingInstall.IsEnabled = true;
        switch (result)
        {
            case OcrPacks.Result.Done:
                bool visible = WindowsOcr.IsAvailable(tag);
                var key = remove
                    ? (visible ? "ocr.removedRestart" : "ocr.removed")
                    : (visible ? "ocr.installed" : "ocr.installedRestart");
                ShowInstallBar(InfoBarSeverity.Success, Loc.F(key, name), withSettings: false);
                break;
            case OcrPacks.Result.Cancelled:
                InstallBar.IsOpen = false;
                break;
            default:
                ShowInstallBar(InfoBarSeverity.Error, Loc.F(remove ? "ocr.removeFailed" : "ocr.installFailed", name), withSettings: !remove);
                break;
        }
        Refresh();
    }

    private void ShowInstallBar(InfoBarSeverity severity, string message, bool withSettings)
    {
        InstallBar.Severity = severity;
        InstallBar.Message = message;
        InstallBar.IsClosable = severity != InfoBarSeverity.Informational;
        if (withSettings)
        {
            var b = new Button { Content = Loc.T("ocr.openSettings") };
            b.Click += OpenLanguageSettings_Click;
            InstallBar.ActionButton = b;
        }
        else InstallBar.ActionButton = null;
        InstallBar.IsOpen = true;
    }

    private void Upscale_Toggled(object sender, RoutedEventArgs e)
    {
        if (!_loading) SettingsStore.Update(s => s.UpscaleSmallText = UpscaleToggle.IsOn);
    }

    private void Enhance_Toggled(object sender, RoutedEventArgs e)
    {
        if (!_loading) SettingsStore.Update(s => s.EnhanceImage = EnhanceToggle.IsOn);
    }

    private async void OpenLanguageSettings_Click(object sender, RoutedEventArgs e) =>
        await Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:regionlanguage"));
}

public sealed record BuiltinLanguageItem(string Name, string Code);

public sealed record OcrLanguageItem(string Name, string Tag, string Pack, bool CanRemove, string? RemoveTip);
