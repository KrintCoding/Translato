using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Translato.Core;
using Translato.Translation;

namespace Translato.Pages;

public sealed partial class TranslationPage : Page
{
    private bool _loading;
    private ProviderInfo _provider = ProviderCatalog.All[0];
    private string _savedKey = "";

    public TranslationPage()
    {
        InitializeComponent();
        ProviderBox.ItemsSource = ProviderCatalog.All;
        WireField(EmailCard, EmailBox);
        WireField(RegionCard, RegionBox);
        WireField(UrlCard, UrlBox);
        WireField(ModelCard, ModelBox);
        EmailCard.Description = _emailState;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        _loading = true;
        ProviderBox.SelectedItem = ProviderCatalog.Get(SettingsStore.Current.Provider);
        FallbackToggle.IsOn = SettingsStore.Current.FallbackToFree;
        _loading = false;
        ShowProvider(ProviderCatalog.Get(SettingsStore.Current.Provider));
        if (TestRing.IsActive) TestResult.Text = Loc.T("tr.test.running");
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        _loading = true;
        KeyBox.Password = _savedKey = "";
        RevealButton.IsChecked = false;
        _loading = false;
    }

    private void ShowProvider(ProviderInfo p)
    {
        _loading = true;
        _provider = p;
        FallbackHeader.Visibility = FallbackCard.Visibility = TranslationService.HasFallback(p.Id) ? Visibility.Visible : Visibility.Collapsed;
        var s = SettingsStore.Current;
        ProviderDescription.Text = p.Description;

        KeyCard.Visibility = Vis(p.Has(ProviderFields.Key));
        UrlCard.Description = "";
        EmailCard.Visibility = Vis(p.Has(ProviderFields.Email));
        RegionCard.Visibility = Vis(p.Has(ProviderFields.Region));
        UrlCard.Visibility = Vis(p.Has(ProviderFields.Url));
        ModelCard.Visibility = Vis(p.Has(ProviderFields.Model));

        KeyCard.Header = Loc.T(p.KeyOptional ? "tr.key.optional" : "tr.key");
        _savedKey = p.Has(ProviderFields.Key) ? Secrets.Load(p.Id) ?? "" : "";
        KeyBox.Password = _savedKey;
        RevealButton.IsChecked = false;
        UpdateKeyState();

        EmailBox.Text = s.MyMemoryEmail;
        UpdateEmailState();
        RegionBox.Text = s.AzureRegion;
        UrlBox.Text = TranslationService.UrlFor(s, p);
        UrlBox.PlaceholderText = p.DefaultUrl ?? "";
        ModelBox.Text = TranslationService.ModelFor(s, p);
        ModelBox.PlaceholderText = p.DefaultModel ?? Loc.T("tr.model.placeholder");

        if (p.KeyUrl != null)
        {
            KeyLink.Content = p.KeyUrlText ?? p.KeyUrl;
            KeyLink.NavigateUri = new Uri(p.KeyUrl);
            KeyLink.Visibility = Visibility.Visible;
        }
        else KeyLink.Visibility = Visibility.Collapsed;

        ResetTest();
        _loading = false;
    }

    private void ResetTest()
    {
        TestResult.Text = "";
        TestIcon.Visibility = Visibility.Collapsed;
    }

    private void ShowTest(bool ok, string text)
    {
        TestIcon.Glyph = ok ? "\uE73E" : "\uE783";
        TestIcon.Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources[
            ok ? "SystemFillColorSuccessBrush" : "SystemFillColorCriticalBrush"];
        TestIcon.Visibility = Visibility.Visible;
        TestResult.Text = text;
    }

    private static Visibility Vis(bool v) => v ? Visibility.Visible : Visibility.Collapsed;

    private void UpdateKeyState()
    {
        bool dirty = KeyBox.Password.Trim() != _savedKey;
        SaveKeyButton.IsEnabled = dirty && KeyBox.Password.Trim().Length > 0;
        DeleteKeyButton.IsEnabled = _savedKey.Length > 0;
        KeyState.Text = dirty
            ? Loc.T("tr.key.unsaved")
            : _savedKey.Length > 0
                ? Loc.F("tr.key.saved", Secrets.Mask(_savedKey))
                : _provider.KeyOptional
                    ? Loc.T("tr.key.optionalHint")
                    : Loc.T("tr.key.none");
    }

    private void Provider_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || ProviderBox.SelectedItem is not ProviderInfo p) return;
        SettingsStore.Update(s => s.Provider = p.Id);
        AppController.Instance.ProviderChanged();
        ShowProvider(p);
    }

    private void Key_Changed(object sender, RoutedEventArgs e)
    {
        if (!_loading) UpdateKeyState();
    }

    private void Reveal_Changed(object sender, RoutedEventArgs e)
    {
        bool show = RevealButton.IsChecked == true;
        KeyBox.PasswordRevealMode = show ? PasswordRevealMode.Visible : PasswordRevealMode.Hidden;
        RevealIcon.Glyph = show ? "" : "";
    }

    private void SaveKey_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Secrets.Save(_provider.Id, KeyBox.Password);
            _savedKey = KeyBox.Password.Trim();
            RevealButton.IsChecked = false;
            AppController.Instance.ProviderChanged();
            UpdateKeyState();
            ResetTest();
        }
        catch (Exception ex)
        {
            KeyState.Text = ex.Message;
        }
    }

    private async void DeleteKey_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = Loc.T("tr.key.deleteTitle"),
            Content = Loc.F("tr.key.deleteText", _provider.Name),
            PrimaryButtonText = Loc.T("common.delete"),
            CloseButtonText = Loc.T("common.cancel"),
            DefaultButton = ContentDialogButton.Close,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        Secrets.Delete(_provider.Id);
        _savedKey = "";
        _loading = true;
        KeyBox.Password = "";
        _loading = false;
        AppController.Instance.ProviderChanged();
        UpdateKeyState();
        ResetTest();
    }

    private void Field_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox box) Commit(box);
    }

    private readonly Dictionary<TextBox, FontIcon> _savedMarks = new();
    private readonly Microsoft.UI.Xaml.Controls.TextBlock _emailState = new() { TextWrapping = TextWrapping.Wrap };

    private void WireField(CommunityToolkit.WinUI.Controls.SettingsCard card, TextBox box)
    {
        var mark = new FontIcon
        {
            Glyph = "\uE73E",
            FontSize = 16,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["SystemFillColorSuccessBrush"],
            Visibility = Visibility.Collapsed,
        };
        ToolTipService.SetToolTip(mark, Loc.T("tr.saved"));
        card.Content = null;
        card.Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { mark, box } };
        _savedMarks[box] = mark;
        box.KeyDown += (_, e) =>
        {
            if (e.Key != Windows.System.VirtualKey.Enter) return;
            e.Handled = true;
            Commit(box);
            App.MainWindow?.ReleaseFocus();
        };
        box.TextChanged += (_, _) =>
        {
            if (!_loading) mark.Visibility = Visibility.Collapsed;
        };
    }

    private void Commit(TextBox box)
    {
        if (_loading) return;
        var p = _provider;
        var value = box.Text.Trim();
        string before = "";
        SettingsStore.Update(s =>
        {
            if (ReferenceEquals(box, EmailBox)) { before = s.MyMemoryEmail; s.MyMemoryEmail = value; }
            else if (ReferenceEquals(box, RegionBox)) { before = s.AzureRegion; s.AzureRegion = value; }
            else if (ReferenceEquals(box, ModelBox)) { before = TranslationService.ModelFor(s, p); s.Models[p.Id] = value; }
            else if (ReferenceEquals(box, UrlBox))
            {
                before = TranslationService.UrlFor(s, p);
                switch (p.Id)
                {
                    case "libre": s.LibreUrl = value; break;
                    case "ollama": s.OllamaUrl = value; break;
                    case "custom": s.CustomUrl = value; break;
                }
            }
        });
        if (value != before) AppController.Instance.ProviderChanged();
        if (ReferenceEquals(box, EmailBox)) UpdateEmailState();
        bool valid = !ReferenceEquals(box, EmailBox) || MyMemoryTranslator.IsValidEmail(value);
        if (value != before && value.Length > 0 && valid && _savedMarks.TryGetValue(box, out var mark)) FlashSaved(mark);
    }

    private void FlashSaved(FontIcon mark)
    {
        mark.Visibility = Visibility.Visible;
        var timer = DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromSeconds(2.5);
        timer.IsRepeating = false;
        timer.Tick += (_, _) => mark.Visibility = Visibility.Collapsed;
        timer.Start();
    }

    private void UpdateEmailState()
    {
        var email = SettingsStore.Current.MyMemoryEmail.Trim();
        if (email.Length == 0)
        {
            _emailState.Text = Loc.T("tr.email.desc");
            _emailState.ClearValue(Microsoft.UI.Xaml.Controls.TextBlock.ForegroundProperty);
        }
        else if (MyMemoryTranslator.IsValidEmail(email))
        {
            _emailState.Text = Loc.T("tr.email.saved");
            _emailState.Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["SystemFillColorSuccessBrush"];
        }
        else
        {
            _emailState.Text = Loc.T("tr.email.invalid");
            _emailState.Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["SystemFillColorCriticalBrush"];
        }
    }

    private void Fallback_Toggled(object sender, RoutedEventArgs e)
    {
        if (!_loading) SettingsStore.Update(s => s.FallbackToFree = FallbackToggle.IsOn);
    }

    private async void Test_Click(object sender, RoutedEventArgs e)
    {
        if (KeyCard.Visibility == Visibility.Visible && KeyBox.Password.Trim() != _savedKey && KeyBox.Password.Trim().Length > 0)
            SaveKey_Click(sender, e);
        if (ModelCard.Visibility == Visibility.Visible) Commit(ModelBox);
        if (UrlCard.Visibility == Visibility.Visible) Commit(UrlBox);

        TestButton.IsEnabled = false;
        TestRing.IsActive = true;
        TestIcon.Visibility = Visibility.Collapsed;
        TestRing.Visibility = Visibility.Visible;
        TestResult.Text = Loc.T("tr.test.running");
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(40));
            await TranslationService.TestAsync(_provider.Id, cts.Token);
            ShowTest(ok: true, Loc.T("tr.test.ok"));
        }
        catch (Exception ex)
        {
            ShowTest(ok: false, TranslationService.Describe(ex));
        }
        finally
        {
            TestButton.IsEnabled = true;
            TestRing.IsActive = false;
            TestRing.Visibility = Visibility.Collapsed;
        }
    }
}
